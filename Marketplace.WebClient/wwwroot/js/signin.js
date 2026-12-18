(() => {
    const form = document.getElementById('signin-form');
    const password = form.elements.Password;
    const toggle = form.querySelector('[aria-controls="signin-password"]');
    const caps = form.querySelector('#caps-warning');
    const submit = form.querySelector('[type=submit]');
    const setVisible = visible => {
        password.type = visible ? 'text' : 'password';
        toggle.setAttribute('aria-label', visible ? 'Hide password' : 'Show password');
        toggle.firstElementChild.className = visible ? 'bi bi-eye-slash' : 'bi bi-eye';
    };
    toggle.hidden = false;
    toggle.onclick = () => setVisible(password.type === 'password');
    password.onkeydown = password.onkeyup = e => caps.hidden = !e.getModifierState('CapsLock');
    password.onblur = () => caps.hidden = true;
    form.querySelector('[role=alert]')?.focus();
    form.addEventListener('submit', () => {
        setVisible(false);
        submit.disabled = true;
        submit.firstChild.textContent = 'Signing in…';
    });
    window.addEventListener('pageshow', () => {
        submit.disabled = false;
        submit.firstChild.textContent = 'Sign in ';
        setVisible(false);
    });
})();
