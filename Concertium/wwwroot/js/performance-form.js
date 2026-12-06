document.addEventListener('DOMContentLoaded', () => {
    const formatSelect = document.getElementById('Format');
    const venueGroup = document.getElementById('venue-field-group');
    const streamGroup = document.getElementById('stream-field-group');

    if (!formatSelect || !venueGroup || !streamGroup) {
        return;
    }

    function updateFormatVisibility() {
        const value = formatSelect.value;
        const showVenue = value === '0' || value === '2';
        const showStream = value === '1' || value === '2';

        venueGroup.classList.toggle('d-none', !showVenue);
        streamGroup.classList.toggle('d-none', !showStream);
    }

    formatSelect.addEventListener('change', updateFormatVisibility);
    updateFormatVisibility();
});