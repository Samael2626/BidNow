// Conexion SignalR compartida por todas las paginas.
// - Usuarios con sesion: se conectan siempre, para recibir "te superaron" o "ganaste" en cualquier pagina.
// - Visitantes: solo se conectan en el detalle de una subasta activa (para ver las pujas en vivo).
// La reconexion es automatica y nunca se rinde (espera creciente hasta 30 s).
(function () {
    const HUB_URL = '/hubs/auction';
    const MAX_RETRY_DELAY_MS = 30000;
    const TOAST_DELAY_MS = 8000;

    const signedIn = document.body.dataset.signedIn === 'true';
    const liveAuction = document.querySelector('#live-auction[data-live="true"]');
    if (typeof signalR === 'undefined' || (!signedIn && !liveAuction)) {
        return;
    }

    // ---------- Toasts (Bootstrap) ----------
    // Se construyen con textContent: los titulos de subastas los escriben usuarios y nunca se insertan como HTML
    function toast(message, variant, link) {
        const container = document.getElementById('toast-container');
        if (!container) {
            return;
        }
        const el = document.createElement('div');
        el.className = 'toast align-items-center border-0 text-bg-' + (variant || 'primary');
        el.setAttribute('role', 'alert');

        const wrapper = document.createElement('div');
        wrapper.className = 'd-flex';
        const body = document.createElement('div');
        body.className = 'toast-body';
        body.textContent = message;
        if (link) {
            const a = document.createElement('a');
            a.href = link.href;
            a.textContent = link.text;
            a.className = 'd-block fw-semibold text-reset mt-1';
            body.appendChild(a);
        }
        const close = document.createElement('button');
        close.type = 'button';
        close.className = 'btn-close btn-close-white me-2 m-auto';
        close.setAttribute('data-bs-dismiss', 'toast');
        close.setAttribute('aria-label', 'Cerrar');

        wrapper.appendChild(body);
        wrapper.appendChild(close);
        el.appendChild(wrapper);
        container.appendChild(el);
        el.addEventListener('hidden.bs.toast', function () { el.remove(); });
        new bootstrap.Toast(el, { delay: TOAST_DELAY_MS }).show();
    }

    // ---------- Conexion ----------
    const connection = new signalR.HubConnectionBuilder()
        .withUrl(HUB_URL)
        .withAutomaticReconnect({
            // 0 s, 1 s, 2 s, 4 s, ... hasta 30 s, para siempre
            nextRetryDelayInMilliseconds: function (context) {
                return Math.min(1000 * Math.pow(2, context.previousRetryCount) / 2, MAX_RETRY_DELAY_MS);
            }
        })
        .build();

    const statusListeners = [];
    const connectedListeners = [];
    let leavingPage = false;

    function setStatus(status) {
        statusListeners.forEach(function (fn) { fn(status); });
    }

    // Se llama en la primera conexion y en cada reconexion. Una conexion reconectada es
    // nueva y no conserva sus grupos: quien use grupos debe volver a unirse aqui.
    function notifyConnected() {
        setStatus('connected');
        connectedListeners.forEach(function (fn) { fn(); });
    }

    connection.onreconnecting(function () { setStatus('reconnecting'); });
    connection.onreconnected(notifyConnected);
    // withAutomaticReconnect solo actua despues de conectar una vez; si se cierra del todo, se reintenta aqui
    connection.onclose(function () {
        if (leavingPage) {
            return;
        }
        setStatus('reconnecting');
        setTimeout(start, MAX_RETRY_DELAY_MS / 6);
    });

    async function start() {
        try {
            await connection.start();
            notifyConnected();
        } catch (err) {
            setStatus('reconnecting');
            setTimeout(start, MAX_RETRY_DELAY_MS / 6);
        }
    }

    // ---------- Avisos personales (le llegan solo a este usuario, en cualquier pagina) ----------
    connection.on('Outbid', function (msg) {
        toast('Te superaron en "' + msg.auctionTitle + '". Nueva puja: ' + msg.newAmountText + '.', 'warning',
            { href: '/Auctions/Details/' + Number(msg.auctionId), text: 'Volver a pujar' });
    });

    connection.on('AuctionWon', function (msg) {
        toast('¡Ganaste "' + msg.auctionTitle + '" por ' + msg.finalPriceText + '!', 'success',
            { href: '/Auctions/Details/' + Number(msg.auctionId), text: 'Ver subasta' });
    });

    // Al salir de la pagina se cierra la conexion: SignalR saca la conexion de todos sus grupos
    window.addEventListener('pagehide', function () {
        leavingPage = true;
        connection.stop();
    });

    window.BidNowLive = {
        connection: connection,
        toast: toast,
        onStatus: function (fn) { statusListeners.push(fn); },
        // fn se ejecuta en cada conexion exitosa; si ya hay conexion, se ejecuta de una vez
        onConnected: function (fn) {
            connectedListeners.push(fn);
            if (connection.state === signalR.HubConnectionState.Connected) {
                fn();
            }
        }
    };

    // Arranca despues de exponer la API para que las paginas alcancen a registrarse
    setTimeout(start, 0);
})();
