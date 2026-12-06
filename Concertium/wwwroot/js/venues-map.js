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

async function initVenuesOverviewMap() {
    const mapContainer = document.getElementById('venues-overview-map');
    if (!mapContainer || typeof maplibregl === 'undefined') {
        return;
    }

    const dataUrl = mapContainer.dataset.url;
    const detailsBaseUrl = mapContainer.dataset.detailsUrl;

    const map = new maplibregl.Map({
        container: 'venues-overview-map',
        style: OPENFREEMAP_STYLE_URL,
        center: DEFAULT_CENTER,
        zoom: 6
    });

    map.addControl(new maplibregl.NavigationControl(), 'top-right');

    try {
        const response = await fetch(dataUrl);
        if (!response.ok) {
            return;
        }

        const venues = await response.json();
        if (!Array.isArray(venues) || venues.length === 0) {
            return;
        }

        const bounds = new maplibregl.LngLatBounds();

        venues.forEach((venue) => {
            const coords = [venue.longitude, venue.latitude];
            bounds.extend(coords);

            const popupContent = document.createElement('div');

            const titleEl = document.createElement('div');
            titleEl.className = 'venue-popup-title';
            titleEl.textContent = venue.name;

            const metaEl = document.createElement('div');
            metaEl.className = 'venue-popup-meta';
            metaEl.textContent = `${venue.city}, ${venue.address}`;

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

            new maplibregl.Marker()
                .setLngLat(coords)
                .setPopup(new maplibregl.Popup({ offset: 25 }).setDOMContent(popupContent))
                .addTo(map);
        });

        if (venues.length === 1) {
            map.setCenter([venues[0].longitude, venues[0].latitude]);
            map.setZoom(14);
        } else {
            map.fitBounds(bounds, { padding: 60, maxZoom: 15 });
        }
    } catch (err) {
        console.error('Failed to load venues map data:', err);
    }
}

document.addEventListener('DOMContentLoaded', () => {
    initVenueCoordinatePicker();
    initVenueDetailsMap();
    initVenuesOverviewMap();
});