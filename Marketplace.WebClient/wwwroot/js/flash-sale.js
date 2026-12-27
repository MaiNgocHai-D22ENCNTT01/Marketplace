(() => {
    const host = document.querySelector('[data-flash-url]');
    if (!host) return;
    let timeout, loading = false;
    function select(id) {
        const target = document.getElementById('sale-' + id);
        if (!target) return;
        host.querySelectorAll('[data-slot]').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.slot === id)));
        host.querySelectorAll('[data-flash-deadline]').forEach(p => p.hidden = p !== target);
    }
    host.addEventListener('click', e => {
        const button = e.target.closest('button');
        if (button?.dataset.slot) select(button.dataset.slot);
        if (button?.hasAttribute('data-retry')) refresh();
        const panel = button?.closest('[data-flash-deadline]');
        if (!panel) return;
        const grid = panel.querySelector('.flash-grid');
        if (button.hasAttribute('data-expand')) {
            const expanded = panel.classList.toggle('expanded');
            button.setAttribute('aria-expanded', String(expanded));
            button.textContent = expanded ? 'Show less' : 'View all (' + grid.childElementCount + ')';
            grid.scrollLeft = 0;
        }
        if (button.dataset.step) {
            const step = Number(button.dataset.step);
            const last = grid.scrollWidth - grid.clientWidth;
            const delta = grid.children[1]?.offsetLeft - grid.children[0].offsetLeft;
            const page = delta ? Math.max(1, Math.floor((grid.clientWidth + 16) / delta)) * delta : grid.clientWidth;
            const left = step > 0 && grid.scrollLeft >= last - 1 ? 0 :
                step < 0 && grid.scrollLeft <= 1 ? last : grid.scrollLeft + step * page;
            grid.scrollTo({left, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth'});
        }
    });
    async function refresh() {
        if (loading) return;
        loading = true;
        clearTimeout(timeout);
        const selected = host.querySelector('[aria-pressed=true]')?.dataset.slot;
        try {
            const response = await fetch(host.dataset.flashUrl, {cache:'no-store'});
            if (!response.ok) throw new Error();
            const html = await response.text();
            if (!html.includes('flash-window')) throw new Error();
            host.innerHTML = html;
            if (selected) select(selected);
            start();
        } catch {
            timeout = setTimeout(refresh, 10000);
        } finally { loading = false; }
    }
    function start() {
        const panels = [...host.querySelectorAll('[data-flash-deadline]')];
        if (!panels.length) {
            timeout = setTimeout(refresh, 60000);
            return;
        }
        const now = Date.now();
        const clocks = panels.map(panel => ({
            panel, timer: panel.querySelector('[role=timer]'),
            end: now + (Date.parse(panel.dataset.flashDeadline) - Date.parse(panel.dataset.serverTime))
        }));
        function tick() {
            let expired = false;
            for (const {panel, timer, end} of clocks) {
                const seconds = Math.max(0, Math.ceil((end - Date.now()) / 1000));
                timer.textContent = [Math.floor(seconds/3600), Math.floor(seconds/60)%60, seconds%60]
                    .map(n => String(n).padStart(2,'0')).join(':');
                if (!seconds) {
                    panel.querySelectorAll('button').forEach(b => b.disabled = true);
                    expired = true;
                }
            }
            timeout = setTimeout(expired ? refresh : tick, expired ? 500 : 1000);
        }
        tick();
    }
    start();
})();
