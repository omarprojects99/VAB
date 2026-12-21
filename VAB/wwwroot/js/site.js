// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Add the antiforgery token to every jQuery POST request.
if (window.jQuery) {
    const verificationToken = document.querySelector('meta[name="request-verification-token"]')?.content;
    $.ajaxSetup({
        beforeSend: function (xhr, settings) {
            if (verificationToken && /^(POST|PUT|PATCH|DELETE)$/i.test(settings.type)) {
                xhr.setRequestHeader('RequestVerificationToken', verificationToken);
            }
        }
    });
}
