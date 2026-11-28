// Detalle de subasta: cuando la cuenta regresiva llega a cero se bloquea el formulario de puja.
// Es solo comodidad visual: el servidor rechaza igual cualquier puja tardia (regla 3).
(function () {
    document.addEventListener('countdown:finished', function () {
        const form = document.getElementById('bid-form');
        if (!form) {
            return;
        }
        form.querySelectorAll('input, button').forEach(function (el) { el.disabled = true; });
        const note = document.createElement('div');
        note.className = 'alert alert-secondary mt-2 mb-0 py-2';
        note.textContent = 'La subasta terminó. Ya no se aceptan pujas.';
        form.appendChild(note);
    });
})();
