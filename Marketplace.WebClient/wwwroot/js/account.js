(() => {
    const dialog = document.getElementById('address-dialog');
    document.getElementById('add-address')?.addEventListener('click', () => dialog.showModal());
    document.getElementById('close-address')?.addEventListener('click', () => dialog.close());
    document.querySelectorAll('[data-delete-address]').forEach(form => form.addEventListener('submit', event => {
        if (!confirm('Delete this shipping address?')) event.preventDefault();
    }));
    const form = document.getElementById('password-form');
    if (form) {
        const check = () => form.elements.ConfirmPassword.setCustomValidity(
            form.elements.NewPassword.value === form.elements.ConfirmPassword.value ? '' : 'The new passwords do not match.');
        form.elements.NewPassword.addEventListener('input', check);
        form.elements.ConfirmPassword.addEventListener('input', check);
    }
})();
