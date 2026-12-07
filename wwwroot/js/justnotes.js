window.justNotesInterop = {
  loadStorage: function (key) {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  },

  saveStorage: function (key, value) {
    try {
      localStorage.setItem(key, value);
    } catch {
      // Ignore storage quota errors
    }
  },

  setTheme: function (theme) {
    document.documentElement.setAttribute('data-theme', theme);
  },

  isSystemDarkMode: function () {
    return !!(window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches);
  },

  downloadTextFile: function (filename, content, mime) {
    const blob = new Blob([content], { type: mime || 'text/markdown;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = filename;
    document.body.appendChild(anchor);
    anchor.click();
    document.body.removeChild(anchor);
    URL.revokeObjectURL(url);
  },

  copyToClipboard: async function (text) {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch {
      return false;
    }
  },

  wrapSelection: function (elementId, prefix, suffix, placeholder) {
    const el = document.getElementById(elementId);
    if (!el) return null;
    const start = el.selectionStart || 0;
    const end = el.selectionEnd || 0;
    const value = el.value || '';
    const selected = value.slice(start, end) || placeholder;
    const nextValue = value.slice(0, start) + prefix + selected + suffix + value.slice(end);
    el.value = nextValue;
    const cursorStart = start + prefix.length;
    el.focus();
    el.setSelectionRange(cursorStart, cursorStart + selected.length);
    return nextValue;
  },

  prefixLine: function (elementId, linePrefix) {
    const el = document.getElementById(elementId);
    if (!el) return null;
    const start = el.selectionStart || 0;
    const value = el.value || '';
    const lineStart = value.lastIndexOf('\n', start - 1) + 1;
    const nextValue = value.slice(0, lineStart) + linePrefix + value.slice(lineStart);
    el.value = nextValue;
    const nextPos = start + linePrefix.length;
    el.focus();
    el.setSelectionRange(nextPos, nextPos);
    return nextValue;
  },

  registerShortcuts: function (dotNetRef) {
    if (window._justNotesShortcutHandler) {
      window.removeEventListener('keydown', window._justNotesShortcutHandler);
    }
    window._justNotesShortcutHandler = function (e) {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        dotNetRef.invokeMethodAsync('OnShortcutSearch');
      } else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'n') {
        e.preventDefault();
        dotNetRef.invokeMethodAsync('OnShortcutNewNote');
      }
    };
    window.addEventListener('keydown', window._justNotesShortcutHandler);
  },

  unregisterShortcuts: function () {
    if (window._justNotesShortcutHandler) {
      window.removeEventListener('keydown', window._justNotesShortcutHandler);
      window._justNotesShortcutHandler = null;
    }
  },

  bindPreviewCheckboxes: function (el, dotNetRef) {
    if (!el || el._cbBound) return;
    el._cbBound = true;
    el.addEventListener('click', function (event) {
      const target = event.target;
      if (target && target.tagName === 'INPUT' && target.type === 'checkbox') {
        const idxAttr = target.getAttribute('data-checkbox-index');
        if (idxAttr !== null) {
          const idx = parseInt(idxAttr, 10);
          if (!Number.isNaN(idx)) {
            dotNetRef.invokeMethodAsync('OnToggleChecklist', idx);
          }
        }
      }
    });
  },

  authRequest: async function (url, payload) {
    try {
      const res = await fetch(url, {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: payload ? JSON.stringify(payload) : undefined
      });
      let data = null;
      try { data = await res.json(); } catch {}
      return {
        ok: res.ok,
        status: res.status,
        error: data && data.error ? data.error : (res.ok ? null : 'Authentication failed.')
      };
    } catch {
      return { ok: false, status: 0, error: 'Network error.' };
    }
  }
};
