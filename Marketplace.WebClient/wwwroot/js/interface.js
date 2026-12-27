(() => {
    const departments = document.querySelector('.departments details');
    if (departments) {
        document.addEventListener('click', e => {
            if (!departments.contains(e.target)) departments.open = false;
        });
        document.addEventListener('keydown', e => {
            if (e.key === 'Escape' && departments.open) {
                departments.open = false;
                departments.querySelector('summary').focus();
            }
        });
    }
    const menu = document.querySelector('.user-menu');
    document.addEventListener('click', e => {
        if (menu?.open && !menu.contains(e.target)) menu.open = false;
    });
    document.addEventListener('keydown', e => {
        if (e.key === 'Escape' && menu?.open) {
            menu.open = false;
            menu.querySelector('summary').focus();
        }
    });
    for (const link of document.querySelectorAll('.mobile-dock a')) {
        if (link.pathname.toLowerCase() === location.pathname.toLowerCase())
            link.setAttribute('aria-current','page');
    }
    const filter = document.querySelector('.order-filter select');
    if (filter) {
        filter.parentElement.hidden = false;
        filter.addEventListener('change', () => {
            for (const order of document.querySelectorAll('.order-card')) {
                const status = order.querySelector('[data-status]')?.dataset.status;
                order.hidden = Boolean(filter.value && filter.value !== status);
            }
        });
    }
    const tools = document.querySelector('.catalog-tools');
    if (tools) {
        const {minPrice, maxPrice} = tools.elements;
        const validate = () => maxPrice.setCustomValidity(minPrice.valueAsNumber > maxPrice.valueAsNumber
            ? 'Maximum price must be at least the minimum price.' : '');
        tools.addEventListener('input', validate);
        validate();
    }
    for (const input of document.querySelectorAll('.auth input[type=password]')) {
        const wrap = document.createElement('span');
        wrap.className = 'password-wrap';
        const toggle = document.createElement('button');
        toggle.type = 'button';
        const icon = document.createElement('i');
        toggle.append(icon);
        const refresh = () => {
            const masked = input.type === 'password';
            toggle.setAttribute('aria-label', masked ? 'Show password' : 'Hide password');
            icon.className = masked ? 'bi bi-eye' : 'bi bi-eye-slash';
        };
        toggle.addEventListener('click', () => {
            input.type = input.type === 'password' ? 'text' : 'password';
            refresh();
        });
        input.before(wrap);
        wrap.append(input,toggle);
        refresh();
    }
    for (const field of document.querySelectorAll('main input[placeholder],main textarea[placeholder]')) {
        if (!field.labels?.length && !field.hasAttribute('aria-label'))
            field.setAttribute('aria-label', field.placeholder);
    }
})();
