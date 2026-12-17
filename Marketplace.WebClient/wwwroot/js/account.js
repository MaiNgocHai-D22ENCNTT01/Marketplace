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

(() => {
    const form = document.querySelector('#profile-form');
    if (!form) return;
    const input = form.elements.photo;
    const image = document.querySelector('#profile-photo');
    const feedback = document.querySelector('#photo-error');
    let original = image.getAttribute('src');
    let preview;
    function restore() {
        if (preview) URL.revokeObjectURL(preview);
        preview = null;
        image.hidden = !original;
        if (original) image.src = original;
        else image.removeAttribute('src');
        feedback.textContent = '';
    }
    image.addEventListener('error', () => {
        if (!preview) { image.hidden = true; return; }
        restore();
        input.value = '';
        feedback.textContent = 'This file could not be opened. Choose another photo.';
    });
    input.addEventListener('change', () => {
        restore();
        const file = input.files[0];
        if (!file) return;
        if (!['image/jpeg','image/png'].includes(file.type) || file.size > 2 * 1024 * 1024 || !file.size) {
            feedback.textContent = 'Choose a JPEG or PNG up to 2 MB.';
            input.value = '';
            return;
        }
        preview = URL.createObjectURL(file);
        image.src = preview;
        image.hidden = false;
    });
    form.addEventListener('reset', restore);
    form.addEventListener('profile-saved', () => {
        original = image.getAttribute('src');
        preview = null;
    });
    form.elements.FullName.addEventListener('input', event => {
        event.target.setCustomValidity(event.target.value.trim() ? '' : 'Enter your full name.');
    });
    form.addEventListener('reset', () => form.elements.FullName.setCustomValidity(''));
})();
