document.addEventListener('DOMContentLoaded', () => {
    const fileInput = document.getElementById('MediaFile');
    if (!fileInput) {
        return;
    }

    const maxBytes = parseInt(fileInput.dataset.maxBytes, 10);
    const maxMb = fileInput.dataset.maxMb;
    const errorSpan = document.querySelector('[data-valmsg-for="MediaFile"]');
    const form = fileInput.closest('form');

    function validateSelectedFile() {
        if (!fileInput.files || fileInput.files.length === 0 || isNaN(maxBytes)) {
            return true;
        }

        const file = fileInput.files[0];
        if (file.size > maxBytes) {
            const actualMb = (file.size / (1024 * 1024)).toFixed(1);
            const message = `Selected file (${actualMb} MB) exceeds the ${maxMb} MB limit.`;

            if (errorSpan) {
                errorSpan.textContent = message;
                errorSpan.classList.remove('field-validation-valid');
                errorSpan.classList.add('field-validation-error');
            }
            return false;
        }

        if (errorSpan) {
            errorSpan.textContent = '';
            errorSpan.classList.remove('field-validation-error');
            errorSpan.classList.add('field-validation-valid');
        }
        return true;
    }

    fileInput.addEventListener('change', validateSelectedFile);

    if (form) {
        form.addEventListener('submit', (e) => {
            if (!validateSelectedFile()) {
                e.preventDefault();
            }
        });
    }
});