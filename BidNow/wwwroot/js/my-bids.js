// "Mis pujas" en vivo: se une al grupo de cada subasta activa de la tabla y actualiza
// precio, reloj y estado (Ganando / Superado / Ganada / Perdida) sin recargar.
(function () {
    const table = document.getElementById('my-bids');
    if (!table || !window.BidNowLive) {
        return;
    }

    const STATES = {
        winning: ['Ganando', 'text-bg-success'],
        outbid: ['Superado', 'text-bg-warning'],
        won: ['Ganada', 'text-bg-primary'],
        lost: ['Perdida', 'text-bg-secondary']
    };

    function row(auctionId) {
        return table.querySelector('tr[data-auction-id="' + Number(auctionId) + '"]');
    }

    function setState(tr, key) {
        const badge = tr.querySelector('[data-role="state"]');
        badge.textContent = STATES[key][0];
        badge.className = 'badge ' + STATES[key][1];
        tr.dataset.state = key;
    }

    // Estado inicial segun el badge que pinto el servidor
    table.querySelectorAll('tr[data-auction-id]').forEach(function (tr) {
        const text = tr.querySelector('[data-role="state"]').textContent.trim();
        tr.dataset.state = text === 'Ganando' ? 'winning' : 'other';
    });

    const connection = window.BidNowLive.connection;

    connection.on('BidPlaced', function (msg) {
        const tr = row(msg.auctionId);
        if (!tr) {
            return;
        }
        tr.querySelector('[data-role="price"]').textContent = msg.amountText;
        const countdown = tr.querySelector('[data-role="countdown"]');
        if (countdown) {
            window.BidNowCountdown.setEndsAt(countdown, msg.endsAtUtc);
        }
    });

    // Solo me llega a mi: alguien supero mi puja
    connection.on('Outbid', function (msg) {
        const tr = row(msg.auctionId);
        if (tr) {
            setState(tr, 'outbid');
        }
    });

    // Al cerrar: si yo iba ganando, la gane; si no, la perdi
    connection.on('AuctionClosed', function (msg) {
        const tr = row(msg.auctionId);
        if (tr) {
            setState(tr, tr.dataset.state === 'winning' ? 'won' : 'lost');
        }
    });

    window.BidNowLive.onConnected(function () {
        table.querySelectorAll('tr[data-live="true"]').forEach(function (tr) {
            connection.invoke('JoinAuction', Number(tr.dataset.auctionId)).catch(function () { });
        });
    });
})();
