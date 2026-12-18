(() => {
    const root = document.querySelector('.purchases');
    const list = document.getElementById('order-list');
    if (!list) return;
    const find = selector => root.querySelector(selector);
    const query = find('#order-query');
    const sort = find('#order-sort');
    const pager = find('.order-pages');
    const tabs = [...root.querySelectorAll('[data-filter]')];
    const normalize = text => text.toLowerCase().normalize('NFD').replace(/\p{M}/gu, '').replace(/đ/g,'d').replace(/#/g,'').trim();
    const records = [...list.children].map((card,index) => ({
        card, index, total: Number(card.dataset.total), category:card.dataset.category,
        text: normalize([card.dataset.id,card.dataset.group,card.querySelector('h2').textContent,
            ...[...card.querySelectorAll('.line-info')].map(el=>el.textContent)].join(' '))
    }));
    let category = 'all';
    let page = 1;
    const limit = 8;
    const sorters = {
        new:(a,b)=>a.index-b.index, old:(a,b)=>b.index-a.index,
        high:(a,b)=>b.total-a.total, low:(a,b)=>a.total-b.total
    };
    function render() {
        const term = normalize(query.value);
        const found = records.filter(row => row.text.includes(term));
        for (const tab of tabs) {
            const key = tab.dataset.filter;
            tab.querySelector('span').textContent = key==='all'?found.length:found.filter(row=>row.category===key).length;
            tab.setAttribute('aria-pressed',String(key===category));
        }
        const filtered = found.filter(row=>category==='all'||row.category===category).sort(sorters[sort.value]);
        const count = filtered.length;
        const pages = Math.max(1,Math.ceil(count/limit));
        page = Math.min(pages, Math.max(1,page));
        const start = (page-1)*limit;
        const visible = filtered.slice(start,start+limit);
        const shown = new Set(visible);
        for (const row of records) row.card.hidden = !shown.has(row);
        for (const row of visible) list.append(row.card);
        find('#order-count').textContent = count>limit ? (start+1)+'–'+(start+visible.length)+' of '+count+' orders'
            : count+' '+(count===1?'order':'orders');
        find('#no-matches').hidden = count!==0;
        find('.purchase-feedback').hidden = !term && category==='all' && count<=limit && sort.value==='new';
        find('#clear-orders').hidden = !term && category==='all' && sort.value==='new';
        pager.hidden = pages===1;
        pager.querySelector('span').textContent = 'Page '+page+' of '+pages;
        find('#prev-orders').disabled = page===1;
        find('#next-orders').disabled = page===pages;
    }
    const refresh = () => { page=1; render(); };
    query.addEventListener('input',refresh);
    sort.addEventListener('change',refresh);
    for (const tab of tabs) tab.addEventListener('click',()=>{
        category=tab.dataset.filter;
        refresh();
        tab.scrollIntoView({block:'nearest',inline:'nearest'});
    });
    find('#clear-orders').addEventListener('click',()=>{
        query.value=''; sort.value='new'; category='all';
        refresh(); find('.purchase-tabs').scrollLeft=0; query.focus();
    });
    function turn(delta) {
        page+=delta; render();
        find('.purchase-tools').scrollIntoView({block:'start'});
        list.querySelector('article:not([hidden]) h2 a')?.focus({preventScroll:true});
    }
    find('#prev-orders').addEventListener('click',()=>turn(-1));
    find('#next-orders').addEventListener('click',()=>turn(1));
    find('.purchase-tools').hidden=false;
    render();

    for(const img of root.querySelectorAll('.purchase-photo img')) {
        if (img.complete && !img.naturalWidth) img.hidden=true;
        img.addEventListener('error',()=>img.hidden=true);
    }
    if(navigator.clipboard) for (const button of root.querySelectorAll('.copy-order')) {
        button.hidden=false;
        button.addEventListener('click',async()=>{
            try {
                await navigator.clipboard.writeText(button.closest('article').dataset.id);
                button.textContent='Copied';
            } catch { button.textContent='Select the ID to copy'; }
        });
    }
    const dialog = find('#order-confirm');
    if (!dialog?.showModal) return;
    const choice = dialog.querySelector('select');
    const submit = dialog.querySelector('[value=yes]');
    let pending;
    for (const form of root.querySelectorAll('[data-decision]')) {
        const cancel = form.dataset.decision==='cancel';
        if(cancel) form.elements.reason.hidden=true;
        form.addEventListener('submit',event=>{
            event.preventDefault();
            pending=form;
            const card=form.closest('article');
            find('#order-confirm-title').textContent=cancel?'Cancel this order?':'Confirm delivery?';
            find('#confirm-order-name').textContent=card.querySelector('h2').textContent.trim()+' · #'+card.dataset.id.slice(0,8).toUpperCase()+' · '+card.querySelector('.purchase-sum strong').textContent;
            find('#order-confirm-note').textContent=cancel?'This cannot be undone. Other orders in the same checkout will stay unchanged.':'Confirm only if you have received and checked every item. This completes your order and closes the return window.';
            choice.parentElement.hidden=!cancel;
            if(cancel) choice.replaceChildren(...[...form.elements.reason.options].map(option=>option.cloneNode(true)));
            submit.className=cancel?'btn btn-danger':'btn btn-primary';
            submit.textContent=cancel?'Cancel order':'Confirm delivery';
            dialog.returnValue='';
            dialog.showModal();
            dialog.querySelector('[value=back]').focus();
        });
    }
    dialog.addEventListener('close',()=>{
        if (dialog.returnValue!=='yes'||!pending) return;
        if (pending.elements.reason) pending.elements.reason.value=choice.value;
        pending.querySelector('button').disabled=true;
        HTMLFormElement.prototype.submit.call(pending);
        pending=null;
    });
})();
