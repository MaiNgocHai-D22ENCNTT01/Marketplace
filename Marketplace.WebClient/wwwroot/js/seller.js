(() => {
    const hub = document.querySelector('.seller-hub');
    const panels = [...hub.querySelectorAll(':scope > section')];
    const tools = [...hub.querySelectorAll('.shop-tools a[href^="#"]')];
    function selectPanel() {
        const selected = panels.find(p => '#' + p.id === location.hash) || panels[0];
        for (const p of panels) p.hidden = p !== selected;
        for (const link of tools) {
            if (link.hash === '#' + selected.id) link.setAttribute('aria-current', 'page');
            else link.removeAttribute('aria-current');
        }
        if (location.hash === '#' + selected.id) {
            hub.scrollIntoView({block:'start'});
            selected.tabIndex = -1;
            selected.focus({preventScroll:true});
        }
    }
    window.addEventListener('hashchange', selectPanel);
    selectPanel();

    const range = hub.querySelector('.range-switch');
    if (!range) return;
    const rows = [...hub.querySelectorAll('.daily-values tbody tr')];
    const charts = [...hub.querySelectorAll('.trend')];
    const money = new Intl.NumberFormat('en-US',{maximumFractionDigits:0});
    const date = new Intl.DateTimeFormat('en-US',{month:'short', day:'numeric',timeZone:'UTC'});
    const short = new Intl.NumberFormat('en-US',{notation:'compact',maximumFractionDigits:1});
    function element(tag, name, text) {
        const el = document.createElement(tag);
        el.className = name;
        if (text !== undefined) el.textContent = text;
        return el;
    }
    function draw(chart, days) {
        const metric = chart.dataset.metric;
        const cash = metric === 'revenue';
        const values = days.map(d => Number(d[metric]));
        const surface = chart.querySelector('.plot');
        const total = chart.querySelector('strong');
        const output = chart.querySelector('output');
        const format = value => money.format(value) + (cash ? ' ₫' : '');
        const labels = days.map(d => date.format(new Date(d.day)));
        const period = labels[0] + ' – ' + labels.at(-1);
        output.textContent = period;
        surface.replaceChildren();
        if (days.some(d => !d[metric]) || values.some(v => !Number.isFinite(v))) {
            total.textContent = '—';
            surface.textContent = 'Data unavailable';
            return;
        }
        total.textContent = format(values.reduce((a,b)=>a+b,0));
        const peak = Math.max(...values);
        if (!peak) {
            surface.append(element('p','no-sales','No completed sales in this period.'));
            return;
        }
        const step = Math.pow(10, Math.floor(Math.log10(peak)));
        const max = Math.ceil(peak / step) * step;
        const ticks = (max % 4 === 0) ? 4 : (max % 2 === 0 ? 2 : max <= 5 ? max : 1);
        const plot = element('div','graph');
        surface.append(plot);
        for (let i=0; i<=ticks; i++) {
            const line = element('div','rule');
            line.style.bottom = (100*i/ticks)+'%';
            line.append(element('span','',short.format(max*i/ticks)));
            plot.append(line);
        }
        const ns = 'http://www.w3.org/2000/svg';
        if (cash) {
            const svg = document.createElementNS(ns,'svg');
            svg.setAttribute('viewBox','0 0 100 100');
            svg.setAttribute('preserveAspectRatio','none');
            svg.setAttribute('aria-hidden','true');
            const points = values.map((v,i)=>[(i+.5)*100/values.length,100-v*100/max]);
            for (const kind of ['polygon','polyline']) {
                const path = document.createElementNS(ns,kind);
                const coords = kind==='polygon' ? [[points[0][0],100],...points,[points.at(-1)[0],100]] : points;
                path.setAttribute('points',coords.join(' '));
                path.setAttribute('vector-effect','non-scaling-stroke');
                svg.append(path);
            }
            plot.append(svg);
        }
        function highlight(index) {
            for (const item of plot.querySelectorAll('.point')) item.classList.toggle('selected',Number(item.dataset.index)===index);
            output.textContent = index<0 ? period : labels[index]+' · '+format(values[index]);
        }
        const interval = Math.ceil(days.length / 5);
        values.forEach((v,i)=>{
            const point = element('button','point');
            point.type = 'button';
            point.dataset.index = i;
            point.setAttribute('aria-label', labels[i]+', '+format(v));
            point.style.setProperty('--level', (100*v/max)+'%');
            point.append(element('span',cash?'dot':'bar'));
            if ((i%interval===0 && i<=days.length-interval) || i===days.length-1)
                point.append(element('small','axis-date',labels[i]));
            for (const event of ['pointerenter','click','focus'])
                point.addEventListener(event,()=>highlight(i));
            plot.append(point);
        });
        plot.addEventListener('pointerleave', e => { if (e.pointerType==='mouse') highlight(-1); });
        plot.addEventListener('focusout',()=>highlight(-1));
    }
    function update(count) {
        const days = rows.slice(-count).map(row=>row.dataset);
        for (const chart of charts) draw(chart,days);
        for (const button of range.children) button.setAttribute('aria-pressed', String(Number(button.dataset.days)===count));
        rows.forEach((row,i)=>row.hidden = i < rows.length-count);
    }
    for (const button of range.children) button.addEventListener('click',()=>update(Number(button.dataset.days)));
    update(7);
    range.hidden = false;
    hub.querySelector('.trend-pair').hidden = false;
})();
