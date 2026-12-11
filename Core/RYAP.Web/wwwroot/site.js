// Peek/Bury (show/hide) buttons for password boxes: <button type="button" data-reveal="the-input-id">.
// One listener on the document, so it keeps working across Blazor's enhanced navigation.
document.addEventListener('click', event => {
    const button = event.target.closest('button[data-reveal]');
    const input = button && document.getElementById(button.dataset.reveal);

    if (!input) {
        return;
    }

    const show = input.type === 'password';
    input.type = show ? 'text' : 'password';
    button.textContent = show ? 'Bury' : 'Peek';
    button.setAttribute('aria-label', show ? 'Bury the password' : 'Peek at the password');
    input.focus();
});

// A filter form marked data-autosubmit looks again as soon as one of its dropdowns changes.
document.addEventListener('change', event => {
    const form = event.target.matches('select') && event.target.closest('form[data-autosubmit]');

    if (form) {
        form.requestSubmit();
    }
});
