// Previsualizacion de imagenes en el formulario de subasta.
// La validacion del cliente es solo una ayuda: la que manda es la del servidor (ImageService).
(function () {
    const input = document.querySelector('input[type="file"][data-preview]');
    if (!input) {
        return;
    }

    const preview = document.querySelector(input.dataset.preview);
    const errorBox = document.getElementById('image-upload-error');
    const maxFiles = parseInt(input.dataset.maxFiles, 10);
    const maxBytes = parseInt(input.dataset.maxMb, 10) * 1024 * 1024;
    const allowed = ['image/jpeg', 'image/png', 'image/webp'];

    input.addEventListener('change', function () {
        preview.innerHTML = '';
        errorBox.textContent = '';
        const files = Array.from(input.files);

        const problems = [];
        if (files.length > maxFiles) {
            problems.push('Puedes subir como máximo ' + maxFiles + ' imagen(es) más.');
        }
        files.forEach(function (file) {
            if (!allowed.includes(file.type)) {
                problems.push('"' + file.name + '" no es JPG, PNG o WEBP.');
            } else if (file.size > maxBytes) {
                problems.push('"' + file.name + '" supera el tamaño máximo.');
            }
        });

        if (problems.length > 0) {
            errorBox.textContent = problems.join(' ');
            input.value = '';
            return;
        }

        files.forEach(function (file) {
            const img = document.createElement('img');
            img.src = URL.createObjectURL(file);
            img.alt = file.name;
            img.className = 'rounded border object-fit-cover';
            img.style.width = '7rem';
            img.style.height = '5rem';
            img.onload = function () { URL.revokeObjectURL(img.src); };
            preview.appendChild(img);
        });
    });
})();
