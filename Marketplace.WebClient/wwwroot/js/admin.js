(() => {
    const active = document.querySelector('.admin-space nav [aria-current]');
    if (active && active.parentElement.scrollWidth > active.parentElement.clientWidth)
        active.parentElement.scrollLeft = active.offsetLeft - active.parentElement.offsetLeft - 10;

    const dialog = document.querySelector('#admin-confirm');
    if (dialog?.showModal) {
        const editor = dialog.querySelector('textarea');
        const confirm = dialog.querySelector('[value=confirm]');
        let pending;
        for (const form of document.querySelectorAll('.record-actions form')) {
            const reason = form.elements.reason;
            if (reason) reason.type = 'hidden';
            form.addEventListener('submit', event => {
                event.preventDefault();
                pending = form;
                const title = form.dataset.operation;
                dialog.querySelector('h2').textContent = title + '?';
                dialog.querySelector('p').textContent = form.dataset.name;
                editor.parentElement.hidden = !reason;
                editor.disabled = !reason;
                editor.value = '';
                editor.setCustomValidity('');
                confirm.textContent = title;
                confirm.className = form.querySelector('.btn-outline-danger') ? 'btn btn-danger' : 'btn btn-primary';
                dialog.returnValue = '';
                dialog.showModal();
                if (reason) editor.focus();
            });
        }
        editor.addEventListener('input', () => editor.setCustomValidity(editor.value.trim() ? '' : 'Enter a reason.'));
        dialog.addEventListener('close', () => {
            if (dialog.returnValue !== 'confirm' || !pending) return;
            if (pending.elements.reason) pending.elements.reason.value = editor.value.trim();
            pending.querySelector('button').disabled = true;
            HTMLFormElement.prototype.submit.call(pending);
            pending = null;
        });
    }

    const trends = document.getElementById('admin-trends');
    if (!trends) return;
    const range = document.getElementById('trend-range');
    const rows = [...document.querySelectorAll('.daily-table tbody tr')];
    const tabs = [...trends.querySelectorAll('[data-field]')];
    const plot = trends.querySelector('.admin-plot');
    const caption = trends.querySelector('output');
    const date = new Intl.DateTimeFormat('en-US',{month:'short', day:'numeric', timeZone:'UTC'});
    const format = (metric,x) => x.toLocaleString('en-US',{maximumFractionDigits:0}) + (metric==='revenue'?' ₫':'');
    let metric = 'revenue';
    function render() {
        const count = Number(range.value);
        const data = rows.slice(-count).map(row => row.dataset);
        rows.forEach((row,i) => row.hidden = i<rows.length-count);
        const labels = data.map(d=>date.format(new Date(d.day)));
        for (const tab of tabs) {
            const field = tab.dataset.field;
            tab.setAttribute('aria-pressed', String(metric===field));
            tab.querySelector('strong').textContent = format(field,data.reduce((sum,d)=>sum+Number(d[field]),0));
        }
        const title = tabs.find(t=>t.dataset.field===metric).firstChild.textContent;
        const values = data.map(d=>Number(d[metric]));
        const peak = Math.max(...values);
        const summary = labels[0]+' – '+labels.at(-1)+' · Peak '+format(metric,peak);
        caption.textContent = summary;
        plot.replaceChildren();
        if (peak===0) {
            plot.textContent = 'No '+title.toLowerCase()+' in this period.';
            return;
        }
        const tick = Math.ceil((values.length-1)/4);
        values.forEach((value,i)=>{
            const button = document.createElement('button');
            button.type = 'button';
            const description = labels[i]+' · '+title+' · '+format(metric,value);
            button.setAttribute('aria-label',description);
            button.style.setProperty('--height',100*value/peak+'%');
            if (i===values.length-1 || (i%tick===0 && i<=values.length-tick)) {
                const label = document.createElement('small');
                label.textContent = labels[i];
                button.append(label);
            }
            function show() {
                plot.querySelector('.picked')?.classList.remove('picked');
                button.classList.add('picked');
                caption.textContent = description;
            }
            button.addEventListener('pointerenter',show);
            button.addEventListener('focus',show);
            button.addEventListener('click',show);
            plot.append(button);
        });
        const reset = () => {
            plot.querySelector('.picked')?.classList.remove('picked');
            caption.textContent=summary;
        };
        plot.onpointerleave = e => { if(e.pointerType==='mouse') reset(); };
        plot.onfocusout = reset;
    }
    for(const tab of tabs) tab.addEventListener('click',()=>{metric=tab.dataset.field;render();});
    range.addEventListener('change',render);
    render();
    range.hidden = false;
    trends.hidden = false;
})();
