// Cuenta regresiva de subastas.
// Uso: <span data-countdown data-ends-at="2026-12-01T15:00:00.0000000Z"></span>
// El reloj del PC del usuario puede estar adelantado o atrasado: se calcula el desfase
// contra la hora del servidor (meta "server-time-utc") y se aplica a todos los calculos.
(function () {
    const SECOND = 1000;
    const MINUTE = 60 * SECOND;
    const HOUR = 60 * MINUTE;
    const DAY = 24 * HOUR;
    const FINISHED_TEXT = 'Subasta finalizada';
    const URGENT_MS = 5 * MINUTE;

    const meta = document.querySelector('meta[name="server-time-utc"]');
    const serverNowAtLoad = meta ? Date.parse(meta.content) : NaN;
    // desfase = hora servidor - hora cliente (en ms). Si falta el meta, se asume 0.
    let offsetMs = isNaN(serverNowAtLoad) ? 0 : serverNowAtLoad - Date.now();

    function serverNow() {
        return Date.now() + offsetMs;
    }

    function pad(n) {
        return String(n).padStart(2, '0');
    }

    function format(ms) {
        if (ms >= DAY) {
            const days = Math.floor(ms / DAY);
            const hours = Math.floor((ms % DAY) / HOUR);
            return days + ' d ' + hours + ' h';
        }
        const hours = Math.floor(ms / HOUR);
        const minutes = Math.floor((ms % HOUR) / MINUTE);
        const seconds = Math.floor((ms % MINUTE) / SECOND);
        return pad(hours) + ':' + pad(minutes) + ':' + pad(seconds);
    }

    function render(el) {
        if (el.dataset.finished === 'true') {
            return;
        }
        const remaining = Date.parse(el.dataset.endsAt) - serverNow();
        if (remaining <= 0) {
            el.textContent = FINISHED_TEXT;
            el.dataset.finished = 'true';
            el.classList.remove('text-danger');
            el.classList.add('text-muted');
            // Aviso para quien quiera reaccionar (ej. ocultar el formulario de puja)
            el.dispatchEvent(new CustomEvent('countdown:finished', { bubbles: true }));
            return;
        }
        el.textContent = format(remaining);
        el.classList.toggle('text-danger', remaining <= URGENT_MS);
    }

    function tick() {
        document.querySelectorAll('[data-countdown]').forEach(render);
    }

    // Permite cambiar la fecha de cierre sin recargar (anti-sniping en vivo, fase 5)
    window.BidNowCountdown = {
        setEndsAt: function (el, isoUtc) {
            el.dataset.endsAt = isoUtc;
            delete el.dataset.finished;
            render(el);
        },
        serverNow: serverNow,
        // Recalcula el desfase con una hora del servidor mas reciente (ej. al reconectar SignalR)
        syncServerTime: function (isoUtc) {
            const parsed = Date.parse(isoUtc);
            if (!isNaN(parsed)) {
                offsetMs = parsed - Date.now();
                tick();
            }
        }
    };

    tick();
    setInterval(tick, SECOND);
})();
