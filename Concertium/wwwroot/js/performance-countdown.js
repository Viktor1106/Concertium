document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('.utc-datetime').forEach((el) => {
        const iso = el.dataset.utc;
        if (!iso) {
            return;
        }

        const date = new Date(iso);
        if (!isNaN(date.getTime())) {
            el.textContent = date.toLocaleString(undefined, {
                dateStyle: 'medium',
                timeStyle: 'short'
            });
        }
    });

    const countdownEl = document.getElementById('performance-countdown');
    if (!countdownEl) {
        return;
    }

    const targetTime = new Date(countdownEl.dataset.startUtc).getTime();
    if (isNaN(targetTime)) {
        return;
    }

    function tick() {
        const diff = targetTime - Date.now();
        if (diff <= 0) {
            countdownEl.textContent = 'Starting now — refresh the page for live status.';
            return false;
        }

        const days = Math.floor(diff / (1000 * 60 * 60 * 24));
        const hours = Math.floor((diff / (1000 * 60 * 60)) % 24);
        const minutes = Math.floor((diff / (1000 * 60)) % 60);
        const seconds = Math.floor((diff / 1000) % 60);

        const parts = [];
        if (days > 0) parts.push(`${days}d`);
        parts.push(`${hours}h`, `${minutes}m`, `${seconds}s`);

        countdownEl.textContent = parts.join(' ');
        return true;
    }

    if (tick()) {
        const timerId = setInterval(() => {
            if (!tick()) {
                clearInterval(timerId);
            }
        }, 1000);
    }
});