let observedElement = null;
let resizeObserver = null;

function syncMetrics(element) {
    element.dataset.chatHeight = element.scrollHeight;
    element.dataset.chatViewport = element.clientHeight;
}

function detachResizeObserver() {
    if (resizeObserver) {
        resizeObserver.disconnect();
        resizeObserver = null;
    }
    observedElement = null;
}

function ensureResizeObserver(element) {
    if (observedElement === element) return;
    detachResizeObserver();
    if (!element || typeof ResizeObserver === 'undefined') return;
    observedElement = element;
    resizeObserver = new ResizeObserver(() => {
        if (!element.isConnected) {
            detachResizeObserver();
            return;
        }
        if (!element.clientHeight) return;
        const previousHeight = Number(element.dataset.chatHeight || 0);
        const previousViewport = Number(element.dataset.chatViewport || element.clientHeight);
        if (previousHeight > 0 && previousHeight - element.scrollTop - previousViewport < 64) {
            element.scrollTop = element.scrollHeight;
        }
        syncMetrics(element);
    });
    resizeObserver.observe(element);
}

export function unfollowMessages() {
    detachResizeObserver();
}

export function followMessages(element, mode) {
    if (!element) {
        detachResizeObserver();
        return;
    }
    ensureResizeObserver(element);
    const previousHeight = Number(element.dataset.chatHeight || 0);
    const previousViewport = Number(element.dataset.chatViewport || element.clientHeight);
    if (mode === 'older') element.scrollTop += element.scrollHeight - previousHeight;
    else if (mode === 'end' || previousHeight - element.scrollTop - previousViewport < 64)
        element.scrollTop = element.scrollHeight;
    syncMetrics(element);
}

export function getAppearance() {
    let value;
    try { value = JSON.parse(localStorage.getItem('mementomori.chat.appearance')); } catch { }
    const number = (n, min, max, fallback) => Number.isFinite(n) ? Math.max(min, Math.min(max, Math.round(n))) : fallback;
    return { textSize: number(value?.textSize, 12, 24, 16), stickerSize: number(value?.stickerSize, 24, 96, 48) };
}

export function saveAppearance(value) {
    try { localStorage.setItem('mementomori.chat.appearance', JSON.stringify(value)); return true; }
    catch { return false; }
}

export function getChannel(account) {
    try { return localStorage.getItem(`mementomori.chat.channel.${account}`); }
    catch { return null; }
}

export function saveChannel(account, channel) {
    try { localStorage.setItem(`mementomori.chat.channel.${account}`, channel); return true; }
    catch { return false; }
}

export function labelGuildDialog() {
    const label = () => {
        const dialog = document.querySelector('.chat-guild-dialog');
        dialog?.setAttribute('aria-labelledby', 'chat-guild-dialog-title');
        return dialog;
    };
    if (label()) return;
    // Inline MudBlazor dialogs render through a separate provider.
    const observer = new MutationObserver(() => { if (label()) observer.disconnect(); });
    observer.observe(document.body, { childList: true, subtree: true });
    setTimeout(() => observer.disconnect(), 1000);
}
