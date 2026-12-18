"use strict";

const API_BASE = "/api";
const FIRST_APOD_DATE = "1995-06-16";
const BATCH_SIZE = 9;            // cards added per scroll step (3 rows on desktop)
const SCROLL_MARGIN_PX = 300;    // start loading before the bottom is reached

const PLACEHOLDER_IMAGE =
    "data:image/svg+xml," + encodeURIComponent(
        "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 400 300'><rect width='400' height='300' fill='#0f172a'/>" +
        "<text x='200' y='165' font-size='64' text-anchor='middle'>🌌</text></svg>");

const $ = (id) => document.getElementById(id);
const els = {
    grid: $("grid"),
    loading: $("loading"),
    error: $("error"),
    errorText: $("error-text"),
    retry: $("retry-button"),
    empty: $("empty"),
    sentinel: $("sentinel"),
    monthEnd: $("month-end"),
    pagination: $("pagination"),
    rangeLabel: $("range-label"),
    datePicker: $("date-picker"),
    cardTemplate: $("card-template"),
    modal: $("modal"),
    modalClose: $("modal-close"),
    modalLoading: $("modal-loading"),
    modalError: $("modal-error"),
    modalErrorText: $("modal-error-text"),
    modalContent: $("modal-content"),
    modalMedia: $("modal-media"),
    modalDate: $("modal-date"),
    modalTitle: $("modal-title"),
    modalCredit: $("modal-credit"),
    modalExplanation: $("modal-explanation"),
    modalHdLink: $("modal-hd-link"),
    modalPermalink: $("modal-permalink"),
};

const state = {
    page: 1,
    totalPages: 1,
    items: [],
    rendered: 0,
    requestId: 0,
    modalRequestId: 0,
    lastFocus: null,
};

// ---------- Helpers ----------

class ApiError extends Error {
    constructor(message, status, detail) {
        super(message);
        this.status = status;
        this.detail = detail;
    }
}

async function getJson(url) {
    let response;
    try {
        response = await fetch(url, { headers: { Accept: "application/json" } });
    } catch {
        throw new ApiError("Could not reach the server. Check your connection and try again.", 0);
    }

    if (!response.ok) {
        let problem = null;
        try { problem = await response.json(); } catch { /* not JSON */ }
        const title = problem?.title ?? `Request failed (${response.status})`;
        const detail = problem?.detail ?? "";
        throw new ApiError(detail ? `${title}: ${detail}` : title, response.status, detail || title);
    }
    return response.json();
}

/** Formats "2026-12-17" as "December 17, 2026" without timezone shifts. */
function formatDate(isoDate, style = "long") {
    const [y, m, d] = isoDate.split("-").map(Number);
    return new Intl.DateTimeFormat("en-US", { dateStyle: style, timeZone: "UTC" })
        .format(new Date(Date.UTC(y, m - 1, d)));
}

/** APOD is published on US Eastern time. */
function todayInEastern() {
    return new Intl.DateTimeFormat("en-CA", { timeZone: "America/New_York" }).format(new Date());
}

function creditText(entry) {
    return entry.credit ? `Credit: ${entry.credit}` : "Public domain · NASA";
}

function isMotion(entry) {
    return entry.mediaType === "video" || entry.mediaType === "iframe";
}

/** For videos the feed's image is a still frame, which doubles as the thumbnail. */
function previewImage(entry) {
    return entry.imageUrl || PLACEHOLDER_IMAGE;
}

function readPageFromUrl() {
    const value = Number.parseInt(new URLSearchParams(location.search).get("page") ?? "1", 10);
    return Number.isInteger(value) && value >= 1 ? value : 1;
}

// ---------- Page loading ----------

function showSkeleton(show) {
    els.loading.hidden = !show;
    if (show && !els.loading.childElementCount) {
        els.loading.innerHTML = Array.from({ length: 6 }, () => `
            <div class="animate-pulse overflow-hidden rounded-2xl bg-slate-900/70 ring-1 ring-white/10">
                <div class="aspect-[4/3] bg-slate-800"></div>
                <div class="space-y-3 p-5">
                    <div class="h-3 w-24 rounded bg-slate-700"></div>
                    <div class="h-5 w-3/4 rounded bg-slate-700"></div>
                    <div class="h-3 w-full rounded bg-slate-800"></div>
                    <div class="h-3 w-5/6 rounded bg-slate-800"></div>
                </div>
            </div>`).join("");
    }
}

function showError(message) {
    els.errorText.textContent = message;
    els.error.hidden = false;
}

async function loadPage(page, { push = false } = {}) {
    const requestId = ++state.requestId;
    state.page = page;

    els.error.hidden = true;
    els.empty.hidden = true;
    els.monthEnd.hidden = true;
    // Drop the previous month first, otherwise the scroll observer could append its
    // remaining cards to the empty grid while the next month is still loading
    state.items = [];
    state.rendered = 0;
    els.sentinel.hidden = true;
    els.grid.replaceChildren();
    showSkeleton(true);

    try {
        const data = await getJson(`${API_BASE}/apod/page/${page}`);
        if (requestId !== state.requestId) return;   // a newer request won

        state.page = data.page;
        state.totalPages = data.totalPages;
        state.items = data.items ?? [];
        state.rendered = 0;

        if (push) {
            history.pushState({ page: data.page }, "", data.page === 1 ? "/" : `/?page=${data.page}`);
        }

        els.rangeLabel.textContent =
            `${formatDate(data.startDate, "medium")} – ${formatDate(data.endDate, "medium")} · Page ${data.page} of ${data.totalPages}`;
        els.empty.hidden = state.items.length > 0;

        renderPagination();
        fillViewport();
    } catch (error) {
        if (requestId !== state.requestId) return;
        if (error.status === 404 && page !== 1) {
            // Page number beyond the archive (e.g. an old bookmark): fall back to the newest month
            history.replaceState({ page: 1 }, "", "/");
            loadPage(1);
            return;
        }
        state.items = [];
        state.rendered = 0;
        els.pagination.hidden = true;
        els.sentinel.hidden = true;
        showError(error.message);
    } finally {
        if (requestId === state.requestId) showSkeleton(false);
    }
}

// ---------- Continuous scroll within a month ----------

function renderNextBatch() {
    const batch = state.items.slice(state.rendered, state.rendered + BATCH_SIZE);
    const fragment = document.createDocumentFragment();
    batch.forEach((entry) => fragment.appendChild(createCard(entry)));
    els.grid.appendChild(fragment);
    state.rendered += batch.length;

    const hasMore = state.rendered < state.items.length;
    els.sentinel.hidden = !hasMore;
    els.monthEnd.hidden = hasMore || state.items.length === 0;
}

/** Adds batches until the sentinel is pushed below the viewport (or the month is fully shown). */
function fillViewport() {
    do {
        renderNextBatch();
    } while (state.rendered < state.items.length &&
             els.sentinel.getBoundingClientRect().top < window.innerHeight + SCROLL_MARGIN_PX);
}

const observer = new IntersectionObserver((entries) => {
    if (entries.some((e) => e.isIntersecting) && state.rendered < state.items.length) {
        fillViewport();
    }
}, { rootMargin: `0px 0px ${SCROLL_MARGIN_PX}px 0px` });
observer.observe(els.sentinel);

function createCard(entry) {
    const card = els.cardTemplate.content.firstElementChild.cloneNode(true);
    card.dataset.date = entry.date;

    const img = card.querySelector("[data-testid='card-image']");
    img.src = previewImage(entry);
    img.alt = entry.altText || entry.title;
    img.addEventListener("error", () => { img.src = PLACEHOLDER_IMAGE; }, { once: true });

    card.querySelector("[data-testid='card-video-badge']").hidden = !isMotion(entry);

    const time = card.querySelector("[data-testid='card-date']");
    time.dateTime = entry.date;
    time.textContent = formatDate(entry.date);

    card.querySelector("[data-testid='card-title']").textContent = entry.title;
    card.querySelector("[data-testid='card-credit']").textContent = creditText(entry);
    card.querySelector("[data-testid='card-description']").textContent = entry.explanation;

    const open = () => openModalWithEntry(entry);
    card.querySelector(".card-media").addEventListener("click", open);
    card.querySelector("[data-testid='card-read-more']").addEventListener("click", open);
    return card;
}

// ---------- Pagination ----------

/** e.g. 1 … 4 5 [6] 7 8 … 384 */
function pageNumbers(current, total) {
    const pages = new Set([1, total]);
    for (let p = current - 2; p <= current + 2; p++) {
        if (p >= 1 && p <= total) pages.add(p);
    }
    const sorted = [...pages].sort((a, b) => a - b);
    const result = [];
    sorted.forEach((p, i) => {
        if (i > 0 && p - sorted[i - 1] > 1) result.push("…");
        result.push(p);
    });
    return result;
}

function pagerButton(label, { page, testId, disabled = false, current = false, ariaLabel }) {
    const button = document.createElement("button");
    button.type = "button";
    button.textContent = label;
    button.dataset.testid = testId;
    button.disabled = disabled;
    if (ariaLabel) button.setAttribute("aria-label", ariaLabel);
    if (current) button.setAttribute("aria-current", "page");
    button.className = [
        "min-w-10 rounded-lg px-3 py-2 text-sm font-medium ring-1 transition",
        current
            ? "bg-indigo-500 text-white ring-indigo-400"
            : "bg-slate-900/80 text-slate-200 ring-white/10 hover:bg-slate-800 hover:ring-indigo-400/50",
        "disabled:cursor-not-allowed disabled:opacity-40 disabled:hover:bg-slate-900/80",
    ].join(" ");
    if (!disabled && !current) {
        button.addEventListener("click", () => {
            loadPage(page, { push: true });
            window.scrollTo({ top: 0, behavior: "smooth" });
        });
    }
    return button;
}

function renderPagination() {
    const { page, totalPages } = state;
    els.pagination.replaceChildren();
    els.pagination.hidden = totalPages < 1;

    els.pagination.appendChild(pagerButton("← Previous", {
        page: page - 1, testId: "page-prev", disabled: page <= 1, ariaLabel: "Previous page",
    }));

    for (const p of pageNumbers(page, totalPages)) {
        if (p === "…") {
            const gap = document.createElement("span");
            gap.textContent = "…";
            gap.className = "px-1 text-slate-500";
            els.pagination.appendChild(gap);
        } else {
            els.pagination.appendChild(pagerButton(String(p), {
                page: p, testId: "page-button", current: p === page, ariaLabel: `Page ${p}`,
            }));
        }
    }

    els.pagination.appendChild(pagerButton("Next →", {
        page: page + 1, testId: "page-next", disabled: page >= totalPages, ariaLabel: "Next page",
    }));
}

// ---------- Modal ----------

function setModalState(view) {
    els.modalLoading.hidden = view !== "loading";
    els.modalError.hidden = view !== "error";
    els.modalContent.hidden = view !== "content";
}

function showModal() {
    if (els.modal.hidden) {
        state.lastFocus = document.activeElement;
        els.modal.hidden = false;
        document.body.classList.add("overflow-hidden");
        els.modalClose.focus();
    }
}

function closeModal() {
    state.modalRequestId++;
    els.modal.hidden = true;
    els.modalMedia.replaceChildren();
    document.body.classList.remove("overflow-hidden");
    state.lastFocus?.focus?.();
}

function renderModalMedia(entry) {
    els.modalMedia.replaceChildren();
    let media;

    if (isMotion(entry) && entry.videoUrl) {
        if (/\.(mp4|webm|ogg|mov)(\?|$)/i.test(entry.videoUrl)) {
            media = document.createElement("video");
            media.src = entry.videoUrl;
            media.controls = true;
            media.playsInline = true;
            if (entry.imageUrl) media.poster = entry.imageUrl;
            media.dataset.testid = "modal-video";
        } else {
            media = document.createElement("iframe");
            media.src = entry.videoUrl;
            media.dataset.testid = "modal-video";
            media.title = entry.title;
            media.allow = "fullscreen; picture-in-picture";
            media.allowFullscreen = true;
        }
        media.className = "aspect-video w-full";
    } else {
        media = document.createElement("img");
        media.src = previewImage(entry);
        media.alt = entry.altText || entry.title;
        media.dataset.testid = "modal-image";
        media.className = "mx-auto max-h-[70vh] w-auto object-contain";
        media.addEventListener("error", () => { media.src = PLACEHOLDER_IMAGE; }, { once: true });
    }
    els.modalMedia.appendChild(media);
}

function openModalWithEntry(entry) {
    state.modalRequestId++;
    els.modal.dataset.date = entry.date;
    renderModalMedia(entry);
    els.modalDate.dateTime = entry.date;
    els.modalDate.textContent = formatDate(entry.date, "full");
    els.modalTitle.textContent = entry.title;
    els.modalCredit.textContent = creditText(entry);
    els.modalExplanation.textContent = entry.explanation;
    els.modalHdLink.hidden = !entry.imageUrl || isMotion(entry);
    if (entry.imageUrl) els.modalHdLink.href = entry.imageUrl;
    els.modalPermalink.hidden = !entry.permalink;
    if (entry.permalink) els.modalPermalink.href = entry.permalink;
    setModalState("content");
    showModal();
}

async function openModalForDate(date) {
    const requestId = ++state.modalRequestId;
    els.modal.dataset.date = date;
    setModalState("loading");
    showModal();

    try {
        const entry = await getJson(`${API_BASE}/apod?date=${encodeURIComponent(date)}`);
        if (requestId !== state.modalRequestId) return;
        openModalWithEntry(entry);
    } catch (error) {
        if (requestId !== state.modalRequestId) return;
        els.modalErrorText.textContent = error.detail || error.message;
        setModalState("error");
    }
}

// ---------- Wiring ----------

els.datePicker.min = FIRST_APOD_DATE;
els.datePicker.max = todayInEastern();
els.datePicker.addEventListener("change", () => {
    const value = els.datePicker.value;
    if (value && value >= FIRST_APOD_DATE && value <= els.datePicker.max) {
        openModalForDate(value);
    }
});

els.retry.addEventListener("click", () => loadPage(state.page));
els.modalClose.addEventListener("click", closeModal);
els.modal.addEventListener("click", (event) => { if (event.target === els.modal) closeModal(); });
document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !els.modal.hidden) closeModal();
});
window.addEventListener("popstate", () => loadPage(readPageFromUrl()));

loadPage(readPageFromUrl());
