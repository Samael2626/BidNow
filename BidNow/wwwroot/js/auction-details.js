// Detalle de subasta en vivo: se une al grupo "auction-{id}" y actualiza precio, contador,
// historial, cuenta regresiva y estado sin recargar. Las pujas propias se envian con fetch.
// Toda la validacion real la hace el servidor (BidService); esto es solo presentacion.
(function () {
    const root = document.getElementById('live-auction');
    if (!root || root.dataset.live !== 'true') {
        return;
    }

    const auctionId = Number(root.dataset.auctionId);
    const $ = function (id) { return document.getElementById(id); };
    const ui = {
        status: $('live-status'),
        statusBadge: $('status-badge'),
        priceLabel: $('price-label'),
        price: $('current-price'),
        bidCount: $('bid-count'),
        countdown: $('countdown'),
        endsAtText: $('ends-at-text'),
        extended: $('extended-notice'),
        minNext: $('min-next-bid'),
        minNextHint: $('min-next-bid-hint'),
        form: $('bid-form'),
        amount: $('Amount'),
        leading: $('leading-box'),
        history: $('bid-history'),
        historyEmpty: $('history-empty'),
        activePanel: $('active-panel'),
        finishedPanel: $('finished-panel'),
        finishedResult: $('finished-result')
    };
    const maxHistory = Number(ui.history.dataset.max) || 20;
    let finished = false;

    function show(el, visible) {
        if (el) {
            el.classList.toggle('d-none', !visible);
        }
    }

    function bidCountText(count) {
        return count === 1 ? '1 puja' : count + ' pujas';
    }

    // Resalta un elemento un momento para que el cambio se note
    function flash(el) {
        if (!el) {
            return;
        }
        el.classList.remove('bid-flash');
        void el.offsetWidth;
        el.classList.add('bid-flash');
    }

    function setMinNextBid(value, text) {
        ui.minNext.textContent = text;
        if (ui.minNextHint) {
            ui.minNextHint.textContent = text;
        }
        if (ui.amount) {
            ui.amount.min = value;
            // Solo se sube el monto sugerido si el usuario tenia uno que ya no alcanza
            if (Number(ui.amount.value) < value) {
                ui.amount.value = value;
            }
        }
    }

    function setLeading(isLeading) {
        show(ui.leading, isLeading);
        show(ui.form, !isLeading);
    }

    function setFormEnabled(enabled) {
        if (ui.form) {
            ui.form.querySelectorAll('input, button').forEach(function (el) { el.disabled = !enabled; });
        }
    }

    function historyItem(bid, isTop) {
        const li = document.createElement('li');
        li.className = 'list-group-item d-flex justify-content-between align-items-center' + (isTop ? ' fw-semibold' : '');
        const who = document.createElement('span');
        who.textContent = bid.bidderAlias;
        const when = document.createElement('span');
        when.className = 'small text-muted d-block fw-normal';
        when.textContent = bid.placedAt;
        who.appendChild(when);
        const amount = document.createElement('span');
        amount.textContent = bid.amount;
        li.appendChild(who);
        li.appendChild(amount);
        return li;
    }

    function prependHistory(bid) {
        const previousTop = ui.history.firstElementChild;
        if (previousTop) {
            previousTop.classList.remove('fw-semibold');
        }
        const li = historyItem(bid, true);
        ui.history.prepend(li);
        while (ui.history.children.length > maxHistory) {
            ui.history.lastElementChild.remove();
        }
        show(ui.historyEmpty, false);
        flash(li);
    }

    function renderHistory(bids) {
        ui.history.replaceChildren.apply(ui.history, bids.map(function (b, i) { return historyItem(b, i === 0); }));
        show(ui.historyEmpty, bids.length === 0);
    }

    function showFinished(winnerAlias, finalPriceText, statusName, badgeClass) {
        finished = true;
        show(ui.activePanel, false);
        show(ui.finishedPanel, true);
        ui.finishedResult.textContent = winnerAlias
            ? 'Ganador: ' + winnerAlias + ' con ' + finalPriceText
            : 'Se cerró sin pujas.';
        ui.statusBadge.textContent = statusName || 'Cerrada';
        ui.statusBadge.className = 'badge ' + (badgeClass || 'text-bg-dark');
        show(ui.status, false);
    }

    // ---------- Estado completo (al unirse y al reconectar) ----------
    function applyState(state) {
        if (!state) {
            return;
        }
        window.BidNowCountdown.syncServerTime(state.serverNowUtc);
        if (!state.isActive) {
            showFinished(state.winnerAlias, state.currentPriceText, state.statusName, state.statusBadgeClass);
            return;
        }
        ui.price.textContent = state.currentPriceText;
        ui.priceLabel.textContent = state.bidCount === 0 ? 'Precio inicial' : 'Precio actual';
        ui.bidCount.textContent = bidCountText(state.bidCount);
        setMinNextBid(state.minNextBid, state.minNextBidText);
        window.BidNowCountdown.setEndsAt(ui.countdown, state.endsAtUtc);
        renderHistory(state.recentBids);
    }

    // ---------- Eventos del servidor ----------
    function onBidPlaced(msg) {
        if (msg.auctionId !== auctionId || finished) {
            return;
        }
        ui.price.textContent = msg.amountText;
        ui.priceLabel.textContent = 'Precio actual';
        ui.bidCount.textContent = bidCountText(msg.bidCount);
        setMinNextBid(msg.minNextBid, msg.minNextBidText);
        prependHistory(msg.bid);
        flash(ui.price);

        // Anti-sniping: el reloj se mueve en todos los navegadores a la vez
        window.BidNowCountdown.setEndsAt(ui.countdown, msg.endsAtUtc);
        ui.endsAtText.textContent = msg.endsAtText;
        if (msg.wasExtended) {
            show(ui.extended, true);
            flash(ui.countdown);
        }
        setFormEnabled(true);
    }

    function onOutbid(msg) {
        if (msg.auctionId === auctionId && !finished) {
            setLeading(false);
        }
    }

    function onClosed(msg) {
        if (msg.auctionId === auctionId) {
            showFinished(msg.winnerAlias, msg.finalPriceText);
        }
    }

    // ---------- Indicador de conexion ----------
    function renderStatus(status) {
        if (!ui.status || finished) {
            return;
        }
        const connected = status === 'connected';
        ui.status.textContent = connected ? 'En vivo' : 'Reconectando...';
        ui.status.className = 'badge ms-auto ' + (connected ? 'text-bg-success' : 'text-bg-warning');
    }

    // ---------- Pujar con fetch (sin recargar la pagina) ----------
    async function submitBid(event) {
        event.preventDefault();
        const button = ui.form.querySelector('button[type="submit"]');
        button.disabled = true;
        try {
            const response = await fetch(ui.form.action, {
                method: 'POST',
                body: new FormData(ui.form), // incluye el token AntiForgery del formulario
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            const data = await response.json();
            window.BidNowLive.toast(data.message, data.success ? 'success' : 'danger');
            if (data.success) {
                setLeading(true);
            }
        } catch (err) {
            // Sin JSON (ej. sesion vencida): se envia el formulario normal como respaldo
            ui.form.submit();
        } finally {
            button.disabled = false;
        }
    }

    if (ui.form) {
        ui.form.addEventListener('submit', submitBid);
    }

    document.addEventListener('countdown:finished', function () {
        setFormEnabled(false);
    });

    if (!window.BidNowLive) {
        return;
    }
    const connection = window.BidNowLive.connection;
    connection.on('BidPlaced', onBidPlaced);
    connection.on('Outbid', onOutbid);
    connection.on('AuctionClosed', onClosed);
    window.BidNowLive.onStatus(renderStatus);
    window.BidNowLive.onConnected(async function () {
        try {
            applyState(await connection.invoke('JoinAuction', auctionId));
        } catch (err) {
            console.error('No se pudo unir a la subasta', err);
        }
    });
})();
