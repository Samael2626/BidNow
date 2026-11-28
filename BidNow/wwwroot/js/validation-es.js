// Mensajes por defecto de jQuery Validate en espanol (los de DataAnnotations ya vienen en espanol)
$.extend($.validator.messages, {
    required: "Este campo es obligatorio.",
    number: "Escribe un número válido.",
    digits: "Escribe solo dígitos.",
    email: "Escribe un correo válido.",
    date: "Escribe una fecha válida.",
    min: $.validator.format("El valor mínimo es {0}."),
    max: $.validator.format("El valor máximo es {0}.")
});
