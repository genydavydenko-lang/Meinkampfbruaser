namespace Browser;

/// <summary>
/// One keyboard router for the two internal pages (start page and workspace).
/// It is injected once per page, never into external websites, and it only reacts to the
/// single arrow key that is valid for that page. Text fields, buttons, open dialogs and
/// active drag operations keep every arrow key for themselves.
/// </summary>
internal static class InternalNavigation
{
    public const string Script = """
<script>
(() => {
  if (window.__psNavRouter) return;
  window.__psNavRouter = true;
  // Negative start value: the very first key press right after the page opens is always allowed.
  let lastNav = -10000;

  const isEmptyNavField = node => {
    const field = node?.closest?.('input,textarea');
    if (!field || field.value !== '') return false;
    // The start search box is focused when a new tab opens. While it is empty the single
    // arrow key does nothing inside it, so the page navigation may use that key. As soon
    // as the user types anything, the field owns every arrow key.
    return field.id === 'q' || field.id === 'filter';
  };

  const ownsArrow = node => {
    if (!node || !node.closest) return false;
    if (node.isContentEditable) return true;
    const field = node.closest('input,textarea,select,[contenteditable=""],[contenteditable="true"],[role="textbox"],[role="searchbox"]');
    if (!field) return false;
    return !isEmptyNavField(field);
  };

  document.addEventListener('keydown', event => {
    if (event.defaultPrevented || event.isComposing || event.repeat) return;
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
    const page = document.body?.dataset.psPage;
    if (page !== 'start' && page !== 'workspace') return;
    const message = event.key === 'ArrowRight' && page === 'start' ? 'workspace:open'
                  : event.key === 'ArrowLeft' && page === 'workspace' ? 'workspace:home'
                  : null;
    if (!message) return;
    if (ownsArrow(event.target) || ownsArrow(document.activeElement)) return;
    if (typeof window.psCanNavigate === 'function' && !window.psCanNavigate(message)) return;
    const now = performance.now();
    if (now - lastNav < 260) return;
    lastNav = now;
    event.preventDefault();
    event.stopPropagation();
    if (typeof window.psBeforeLeave === 'function') window.psBeforeLeave(message);
    if (window.chrome?.webview) window.chrome.webview.postMessage(message);
  }, true);
})();
</script>
""";
}
