(() => {
    const input = document.querySelector('#header-keyword');
    const panel = document.querySelector('#search-suggestions');
    const form = input.form;
    let timer, pending, generation = 0;
    function close() {
        generation++;
        clearTimeout(timer);
        pending?.abort();
        panel.hidden = true;
        panel.replaceChildren();
        input.setAttribute('aria-expanded', 'false');
    }
    function show() {
        panel.hidden = false;
        input.setAttribute('aria-expanded', 'true');
    }
    function message(text) {
        const status = document.createElement('div');
        status.className = 'suggest-message';
        status.setAttribute('role', 'status');
        status.textContent = text;
        panel.replaceChildren(status);
        show();
    }
    function recent() {
        if (input.value) return;
        try {
            const terms = JSON.parse(localStorage.getItem('recentTerms') || '[]');
            if (!Array.isArray(terms) || !terms.length) return;
            message('Recent searches');
            for (const value of terms.slice(0, 5)) {
                if (typeof value !== 'string') continue;
                const link = document.createElement('a');
                const url = new URL(form.action);
                url.searchParams.set('keyword', value);
                link.href = url.href;
                link.textContent = value;
                panel.append(link);
            }
        } catch { /* Storage may be unavailable. */ }
    }
    function search() {
        close();
        const q = input.value.trim();
        if (q.length < 2) return;
        const current = generation;
        timer = setTimeout(async () => {
            message('Searching…');
            pending = new AbortController();
            try {
                const url = new URL(panel.dataset.url, location.href);
                url.searchParams.set('q', q);
                const response = await fetch(url, { signal: pending.signal });
                if (!response.ok) throw new Error();
                const html = await response.text();
                if (current !== generation) return;
                panel.innerHTML = html;
                show();
            } catch {
                if (current === generation) message('Suggestions unavailable. Press Enter to search.');
            }
        }, 350);
    }
    input.addEventListener('focus', recent);
    input.addEventListener('compositionstart', close);
    input.addEventListener('compositionend', search);
    input.addEventListener('input', e => { if (!e.isComposing) search(); });
    const loading = document.createElement('div');
    loading.className = 'catalog-loading';
    loading.setAttribute('role', 'status');
    loading.hidden = true;
    loading.textContent = 'Loading products…';
    document.body.append(loading);
    for (const target of [form, document.querySelector('.catalog-tools')]) {
        target?.addEventListener('submit', () => {
            close();
            loading.hidden = false;
        });
    }
    window.addEventListener('pageshow', () => { loading.hidden = true; close(); });
    form.addEventListener('focusout', e => { if (!form.contains(e.relatedTarget)) close(); });
    document.addEventListener('pointerdown', e => { if (!form.contains(e.target)) close(); });
    form.addEventListener('keydown', e => {
        if (panel.hidden) return;
        if (e.key === 'Escape') { input.focus(); close(); return; }
        if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
        e.preventDefault();
        const links = [...panel.querySelectorAll('a')];
        if (!links.length) return;
        const next = links.indexOf(document.activeElement) + (e.key === 'ArrowDown' ? 1 : -1);
        (next < 0 ? input : links[Math.min(next, links.length - 1)]).focus();
    });
})();
