const OPENFREEMAP_STYLE_URL = 'https://tiles.openfreemap.org/styles/liberty';
const DEFAULT_CENTER = [30.5234, 50.4501]; // Kyiv [lng, lat]

function initVenueCoordinatePicker() {
    const mapContainer = document.getElementById('venue-picker-map');
    const latInput = document.getElementById('Latitude');
    const lngInput = document.getElementById('Longitude');

    if (!mapContainer || !latInput || !lngInput || typeof maplibregl === 'undefined') {
        return;
    }

    const parsedLat = parseFloat(latInput.value);
    const parsedLng = parseFloat(lngInput.value);
    const hasInitialCoords = !isNaN(parsedLat) && !isNaN(parsedLng) && (parsedLat !== 0 || parsedLng !== 0);

    const initialCenter = hasInitialCoords ? [parsedLng, parsedLat] : DEFAULT_CENTER;
    const initialZoom = hasInitialCoords ? 14 : 6;

    const map = new maplibregl.Map({
        container: 'venue-picker-map',
        style: OPENFREEMAP_STYLE_URL,
        center: initialCenter,
        zoom: initialZoom
    });

    map.addControl(new maplibregl.NavigationControl(), 'top-right');

    let marker = null;

    function updateInputs(lngLat) {
        latInput.value = lngLat.lat.toFixed(6);
        lngInput.value = lngLat.lng.toFixed(6);
    }

    function setMarker(lngLat, recenter) {
        if (!marker) {
            marker = new maplibregl.Marker({ draggable: true })
                .setLngLat(lngLat)
                .addTo(map);

            marker.on('dragend', () => {
                updateInputs(marker.getLngLat());
            });
        } else {
            marker.setLngLat(lngLat);
        }

        if (recenter) {
            map.flyTo({ center: lngLat, zoom: Math.max(map.getZoom(), 14) });
        }
    }

    if (hasInitialCoords) {
        setMarker({ lng: parsedLng, lat: parsedLat }, false);
    }

    map.on('click', (e) => {
        setMarker(e.lngLat, false);
        updateInputs(e.lngLat);
    });

    function syncFromInputs() {
        const lat = parseFloat(latInput.value);
        const lng = parseFloat(lngInput.value);

        if (!isNaN(lat) && !isNaN(lng) && lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180) {
            setMarker({ lng, lat }, true);
        }
    }

    latInput.addEventListener('change', syncFromInputs);
    lngInput.addEventListener('change', syncFromInputs);
}

function initVenueDetailsMap() {
    const mapContainer = document.getElementById('venue-details-map');
    if (!mapContainer || typeof maplibregl === 'undefined') {
        return;
    }

    const lat = parseFloat(mapContainer.dataset.lat);
    const lng = parseFloat(mapContainer.dataset.lng);
    const title = mapContainer.dataset.name || '';
    const address = mapContainer.dataset.address || '';

    if (isNaN(lat) || isNaN(lng)) {
        return;
    }

    const map = new maplibregl.Map({
        container: 'venue-details-map',
        style: OPENFREEMAP_STYLE_URL,
        center: [lng, lat],
        zoom: 15
    });

    map.addControl(new maplibregl.NavigationControl(), 'top-right');

    const popupContent = document.createElement('div');
    const titleEl = document.createElement('div');
    titleEl.className = 'venue-popup-title';
    titleEl.textContent = title;

    const addrEl = document.createElement('div');
    addrEl.className = 'venue-popup-meta';
    addrEl.textContent = address;

    popupContent.append(titleEl, addrEl);

    new maplibregl.Marker()
        .setLngLat([lng, lat])
        .setPopup(new maplibregl.Popup({ offset: 25 }).setDOMContent(popupContent))
        .addTo(map);
}

function initVenuesOverviewMap() {
    const mapContainer = document.getElementById('venues-overview-map');
    if (!mapContainer || typeof maplibregl === 'undefined') {
        return;
    }

    const dataUrl = mapContainer.dataset.url;
    const detailsBaseUrl = mapContainer.dataset.detailsUrl;

    const searchInput = document.getElementById('mapSearchQuery');
    const timeSelect = document.getElementById('mapTimeFilter');
    const formatSelect = document.getElementById('mapFormatFilter');
    const recordingsCheckbox = document.getElementById('mapHasRecordings');
    const filterBtn = document.getElementById('mapFilterBtn');
    const resetBtn = document.getElementById('mapResetBtn');

    const map = new maplibregl.Map({
        container: 'venues-overview-map',
        style: OPENFREEMAP_STYLE_URL,
        center: DEFAULT_CENTER,
        zoom: 6
    });

    map.addControl(new maplibregl.NavigationControl(), 'top-right');

    let activeMarkers = [];

    function clearMarkers() {
        activeMarkers.forEach((marker) => marker.remove());
        activeMarkers = [];
    }

    function buildPopupContent(venue) {
        const popupContent = document.createElement('div');

        const titleEl = document.createElement('div');
        titleEl.className = 'venue-popup-title';
        titleEl.textContent = venue.name;

        const metaEl = document.createElement('div');
        metaEl.className = 'venue-popup-meta';
        metaEl.textContent = venue.address ? `${venue.city}, ${venue.address}` : venue.city;

        popupContent.append(titleEl, metaEl);

        if (Array.isArray(venue.performances) && venue.performances.length > 0) {
            const sectionLabel = document.createElement('div');
            sectionLabel.className = 'venue-popup-section-label';
            sectionLabel.textContent = 'Performances';

            const listEl = document.createElement('ul');
            listEl.className = 'venue-popup-perf-list';

            venue.performances.forEach((perf) => {
                const itemEl = document.createElement('li');
                itemEl.className = 'venue-popup-perf-item';

                const perfLink = document.createElement('a');
                perfLink.href = `/Performances/Details/${perf.id}`;
                perfLink.textContent = `${perf.title} (${perf.startDate} · ${perf.status})`;

                itemEl.appendChild(perfLink);
                listEl.appendChild(itemEl);
            });

            popupContent.append(sectionLabel, listEl);
        }

        const linkEl = document.createElement('a');
        linkEl.href = `${detailsBaseUrl}/${venue.id}`;
        linkEl.className = 'btn btn-sm btn-primary';
        linkEl.textContent = 'View Venue';

        popupContent.appendChild(linkEl);
        return popupContent;
    }

    async function loadVenues() {
        try {
            const params = new URLSearchParams();
            if (searchInput && searchInput.value.trim()) {
                params.set('searchQuery', searchInput.value.trim());
            }
            if (timeSelect && timeSelect.value) {
                params.set('timeFilter', timeSelect.value);
            }
            if (formatSelect && formatSelect.value) {
                params.set('formatFilter', formatSelect.value);
            }
            if (recordingsCheckbox && recordingsCheckbox.checked) {
                params.set('hasRecordings', 'true');
            }

            const queryString = params.toString();
            const requestUrl = queryString ? `${dataUrl}?${queryString}` : dataUrl;

            const response = await fetch(requestUrl);
            if (!response.ok) {
                return;
            }

            const venues = await response.json();
            clearMarkers();

            if (!Array.isArray(venues) || venues.length === 0) {
                return;
            }

            const bounds = new maplibregl.LngLatBounds();
            let plottedCount = 0;

            venues.forEach((venue) => {
                if (venue.latitude == null || venue.longitude == null) {
                    return;
                }

                const coords = [venue.longitude, venue.latitude];
                bounds.extend(coords);
                plottedCount++;

                const marker = new maplibregl.Marker()
                    .setLngLat(coords)
                    .setPopup(new maplibregl.Popup({ offset: 25 }).setDOMContent(buildPopupContent(venue)))
                    .addTo(map);

                activeMarkers.push(marker);
            });

            if (plottedCount === 1) {
                const single = venues.find((v) => v.latitude != null && v.longitude != null);
                map.flyTo({ center: [single.longitude, single.latitude], zoom: 14 });
            } else if (plottedCount > 1) {
                map.fitBounds(bounds, { padding: 60, maxZoom: 15 });
            }
        } catch (err) {
            console.error('Failed to load venues map data:', err);
        }
    }

    if (filterBtn) {
        filterBtn.addEventListener('click', loadVenues);
    }

    if (searchInput) {
        searchInput.addEventListener('keydown', (e) => {
            if (e.key === 'Enter') {
                e.preventDefault();
                loadVenues();
            }
        });
    }

    if (resetBtn) {
        resetBtn.addEventListener('click', () => {
            if (searchInput) searchInput.value = '';
            if (timeSelect) timeSelect.value = '';
            if (formatSelect) formatSelect.value = '';
            if (recordingsCheckbox) recordingsCheckbox.checked = false;
            loadVenues();
        });
    }

    loadVenues();
}

document.addEventListener('DOMContentLoaded', () => {
    initVenueCoordinatePicker();
    initVenueDetailsMap();
    initVenuesOverviewMap();
});