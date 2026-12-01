// Bloquea en el navegador los caracteres que un campo no admite (RNF-09).
// Se activa con data-filter="digits|money|search|code|name|username" en el <input>. También cubre
// pegar texto. La API valida otra vez: esto es solo ayuda inmediata al cajero.
(function () {
  // Cada filtro recibe el texto escrito y devuelve el texto sin los caracteres no permitidos.
  const filters = {
    // Solo dígitos (cédula y cantidades).
    digits: v => v.replace(/\D/g, ''),
    // Dinero y porcentajes: dígitos y un único punto, máximo 2 decimales. La coma se
    // convierte en punto para que "10,50" no termine siendo 1050.
    money: v => {
      v = v.replace(/,/g, '.').replace(/[^\d.]/g, '');
      const i = v.indexOf('.');
      if (i < 0) return v;
      return v.slice(0, i + 1) + v.slice(i + 1).replace(/\./g, '').slice(0, 2);
    },
    // Búsqueda de productos/ventas: letras, números, espacios y - . _ /
    search: v => v.replace(/[^\p{L}\p{N} .\-_/]/gu, ''),
    // Códigos de producto: sin espacios.
    code: v => v.replace(/[^\p{L}\p{N}.\-_/]/gu, ''),
    // Usuario de Odoo: letras, números y . _ - @
    username: v => v.replace(/[^\p{L}\p{N}._\-@]/gu, ''),
    // Nombres: letras (con tildes y ñ), espacio, punto, apóstrofe y guion.
    name: v => v.replace(/[^\p{L} .'\-]/gu, '')
  };

  // Un solo escuchador para toda la página: en cada tecla o pegado limpia el campo
  // si tiene data-filter y conserva la posición del cursor.
  document.addEventListener('input', e => {
    const el = e.target;
    const filter = el && el.dataset && filters[el.dataset.filter];
    if (!filter || e.isComposing) return;
    const clean = filter(el.value);
    if (clean === el.value) return;
    // Se corrige la posición del cursor según cuántos caracteres se quitaron.
    const caret = Math.max(0, (el.selectionStart ?? clean.length) - (el.value.length - clean.length));
    el.value = clean;
    try { el.setSelectionRange(caret, caret); } catch { /* tipos sin selección */ }
  }, true);
})();
