for (const source of document.querySelectorAll('select[name="groupName"]')) {
    const boxes = source.form.querySelectorAll('input[name="grants"]');
    function showPermissions() {
        const group = source.selectedOptions[0].dataset.grants?.split(',');
        for (const box of boxes) {
            box.disabled = !!group;
            if (group) box.checked = group.includes(box.value);
        }
    }
    source.addEventListener('change', showPermissions);
    showPermissions();
}
