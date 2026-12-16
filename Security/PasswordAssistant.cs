using System.Text.Json;

namespace Browser.Security;

internal static class PasswordAssistant
{
    public static bool TryNormalizeOrigin(string? value, out string origin)
    {
        origin = string.Empty;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host))
            return false;

        origin = uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        return true;
    }

    public static bool OriginsEqual(string? left, string? right) =>
        TryNormalizeOrigin(left, out var a) &&
        TryNormalizeOrigin(right, out var b) &&
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static readonly string DocumentScript = """
(() => {
  if (window.__packetStauzerPasswordAgent) return;
  if (location.protocol !== 'http:' && location.protocol !== 'https:') return;
  window.__packetStauzerPasswordAgent = true;

  const origin = location.origin;
  let accounts = [];
  let panel = null;
  let lookupSent = false;

  const send = payload => {
    try {
      if (window.chrome && chrome.webview)
        chrome.webview.postMessage('password:' + JSON.stringify({ ...payload, origin }));
    } catch (_) { }
  };

  const visible = el => {
    if (!el || el.disabled || el.type === 'hidden') return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.display !== 'none' && style.visibility !== 'hidden' &&
      rect.width > 0 && rect.height > 0;
  };

  const passwordFields = root => [...(root || document).querySelectorAll('input[type="password"]')]
    .filter(visible);

  const usernameField = form => {
    const root = form || document;
    const candidates = [
      ...root.querySelectorAll('input[autocomplete="username"],input[autocomplete="email"],input[type="email"],input[type="text"],input:not([type])')
    ];
    return candidates.find(el => visible(el) && !el.disabled && el.type !== 'password' &&
      !/search|one-time-code|tel|url/i.test(el.autocomplete || el.type || '')) || null;
  };

  const removePanel = () => {
    if (panel) panel.remove();
    panel = null;
  };

  const renderPanel = () => {
    const fields = passwordFields(document);
    if (!fields.length || !accounts.length) { removePanel(); return; }
    removePanel();

    const host = document.createElement('div');
    host.id = '__packetstauzer-password-helper';
    host.style.cssText = 'all:initial;position:fixed;top:14px;right:14px;z-index:2147483647;pointer-events:auto;';
    const shadow = host.attachShadow({ mode: 'closed' });
    const style = document.createElement('style');
    style.textContent = `
      *{box-sizing:border-box;font-family:Segoe UI,Arial,sans-serif}
      .box{width:min(330px,calc(100vw - 28px));padding:13px;border:1px solid rgba(145,150,175,.42);
        border-radius:14px;background:#202330;color:#f5f6fb;box-shadow:0 12px 38px rgba(0,0,0,.32)}
      .head{display:flex;align-items:center;justify-content:space-between;gap:8px;margin-bottom:8px}
      .title{font-size:13px;font-weight:650}.hint{font-size:11px;color:#b6bbca;margin:0 0 9px}
      .close{border:0;background:transparent;color:#c9cddd;font-size:18px;padding:0 4px;cursor:pointer}
      .account{display:block;width:100%;padding:9px 10px;margin-top:6px;border:1px solid rgba(255,255,255,.13);
        border-radius:9px;background:rgba(255,255,255,.06);color:#fff;text-align:left;font-size:12px;cursor:pointer}
      .account:hover{background:rgba(255,255,255,.14)}
      .foot{font-size:10px;color:#aab0c2;margin-top:9px;line-height:1.35}
    `;
    const box = document.createElement('div'); box.className = 'box';
    const head = document.createElement('div'); head.className = 'head';
    const title = document.createElement('div'); title.className = 'title'; title.textContent = 'Сохранённые аккаунты';
    const close = document.createElement('button'); close.className = 'close'; close.type = 'button'; close.textContent = '×';
    close.addEventListener('click', removePanel);
    head.append(title, close);
    const hint = document.createElement('p'); hint.className = 'hint'; hint.textContent = 'Выберите аккаунт для заполнения полей. Форма не будет отправлена автоматически.';
    box.append(head, hint);
    accounts.slice(0, 8).forEach(account => {
      const button = document.createElement('button');
      button.type = 'button'; button.className = 'account';
      button.textContent = account.username || account.site || 'Аккаунт без логина';
      button.addEventListener('click', () => {
        send({ action: 'fill', id: account.id });
        removePanel();
      });
      box.append(button);
    });
    const foot = document.createElement('div'); foot.className = 'foot';
    foot.textContent = 'Пароль будет вставлен только после подтверждения в браузере.';
    box.append(foot);
    shadow.append(style, box);
    document.documentElement.append(host);
    panel = host;
  };

  const fillFields = data => {
    if (!data || data.origin !== origin || typeof data.password !== 'string') return;
    const fields = passwordFields(document);
    if (!fields.length) return;
    const password = fields[0];
    const form = password.form || password.closest('form') || document;
    const username = usernameField(form);
    const setValue = (field, value) => {
      if (!field) return;
      const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
      if (setter) setter.call(field, value); else field.value = value;
      field.dispatchEvent(new Event('input', { bubbles: true }));
      field.dispatchEvent(new Event('change', { bubbles: true }));
    };
    if (username && typeof data.username === 'string') setValue(username, data.username);
    setValue(password, data.password);
    removePanel();
  };

  if (window.chrome && chrome.webview) {
    chrome.webview.addEventListener('message', event => {
      const raw = event.data;
      if (typeof raw !== 'string' || !raw.startsWith('password:')) return;
      const payload = raw.slice('password:'.length);
      try {
        if (payload.startsWith('accounts:')) {
          const result = JSON.parse(payload.slice('accounts:'.length));
          if (result.origin !== origin || !Array.isArray(result.accounts)) return;
          accounts = result.accounts.filter(x => x && typeof x.id === 'string');
          renderPanel();
        } else if (payload.startsWith('fill:')) {
          fillFields(JSON.parse(payload.slice('fill:'.length)));
        }
      } catch (_) { }
    });
  }

  const requestAccounts = () => {
    if (lookupSent) return;
    lookupSent = true;
    send({ action: 'lookup' });
  };

  document.addEventListener('submit', event => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement)) return;
    const password = passwordFields(form)[0];
    const username = usernameField(form);
    const enteredUsername = String(username?.value || '').trim().slice(0, 1024);
    if (!password || !password.value) {
      // Multi-step sign-in pages (for example, account portals) submit the username first.
      if (enteredUsername) {
        try { sessionStorage.setItem('__packetstauzer_login_user', enteredUsername); } catch (_) { }
      }
      return;
    }
    let rememberedUsername = '';
    try {
      rememberedUsername = sessionStorage.getItem('__packetstauzer_login_user') || '';
      sessionStorage.removeItem('__packetstauzer_login_user');
    } catch (_) { }
    send({
      action: 'save',
      site: String(document.title || location.hostname).slice(0, 512),
      username: String(enteredUsername || rememberedUsername).slice(0, 1024),
      password: String(password.value).slice(0, 4096)
    });
  }, true);

  const observeForms = () => {
    if (!document.documentElement || window.__packetStauzerPasswordObserver) return;
    // Observe the site, but ignore our own popup mutations to avoid a render loop.
    window.__packetStauzerPasswordObserver = new MutationObserver(records => {
      const changedLoginUi = records.some(record =>
        [...record.addedNodes, ...record.removedNodes].some(node =>
          node.nodeType === 1 && node.id !== '__packetstauzer-password-helper' &&
          (node.matches?.('input[type="password"],form') || node.querySelector?.('input[type="password"]'))));
      if (accounts.length && changedLoginUi) renderPanel();
    });
    window.__packetStauzerPasswordObserver.observe(document.documentElement, { childList: true, subtree: true });
  };

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', () => { requestAccounts(); observeForms(); }, { once: true });
  } else {
    requestAccounts(); observeForms();
  }
  window.addEventListener('pageshow', requestAccounts, { once: true });
  setTimeout(requestAccounts, 700);
})();
""";
}
