(function () {
    if ('serviceWorker' in navigator) {
        window.addEventListener('load', function () {
            navigator.serviceWorker.register('/sw.js').catch(function () { });
        });
    }

    var overlayId = 'apt-offline-overlay';
    var styleId = 'apt-offline-style';

    function ensureStyles() {
        if (document.getElementById(styleId)) return;
        var style = document.createElement('style');
        style.id = styleId;
        style.textContent =
            '#' + overlayId + '{display:none;position:fixed;inset:0;z-index:99999;background:rgba(15,23,42,0.72);backdrop-filter:blur(6px);align-items:center;justify-content:center;padding:24px;}' +
            '#' + overlayId + ' .apt-off-card{background:#ffffff;color:#1e293b;border:1px solid #e2e8f0;border-radius:20px;max-width:440px;width:100%;padding:38px 30px;text-align:center;box-shadow:0 24px 60px rgba(0,0,0,0.28);font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,sans-serif;}' +
            '#' + overlayId + ' .apt-off-icon{width:68px;height:68px;border-radius:50%;background:rgba(239,68,68,0.12);color:#dc2626;display:inline-flex;align-items:center;justify-content:center;margin-bottom:18px;}' +
            '#' + overlayId + ' .apt-off-title{font-size:20px;font-weight:700;margin:0 0 10px 0;}' +
            '#' + overlayId + ' .apt-off-desc{font-size:14px;color:#64748b;line-height:1.6;margin:0 0 24px 0;}' +
            '#' + overlayId + ' .apt-off-btn{padding:11px 24px;border-radius:10px;border:none;background:#4154f1;color:#fff;font-size:14px;font-weight:600;cursor:pointer;}' +
            'html.dark-mode #' + overlayId + ' .apt-off-card{background:#1b1f2a;color:#e4e6eb;border-color:#2c3242;}' +
            'html.dark-mode #' + overlayId + ' .apt-off-icon{background:rgba(239,68,68,0.16);color:#f87171;}' +
            'html.dark-mode #' + overlayId + ' .apt-off-desc{color:#9aa3b2;}' +
            'html.dark-mode #' + overlayId + ' .apt-off-btn{background:#6d8bff;}';
        document.head.appendChild(style);
    }

    function getOverlay() {
        ensureStyles();
        var el = document.getElementById(overlayId);
        if (el) return el;

        el = document.createElement('div');
        el.id = overlayId;
        el.innerHTML =
            '<div class="apt-off-card">' +
                '<div class="apt-off-icon">' +
                    '<svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">' +
                        '<line x1="1" y1="1" x2="23" y2="23"></line>' +
                        '<path d="M16.72 11.06A10.94 10.94 0 0 1 19 12.55"></path>' +
                        '<path d="M5 12.55a10.94 10.94 0 0 1 5.17-2.39"></path>' +
                        '<path d="M10.71 5.05A16 16 0 0 1 22.58 9"></path>' +
                        '<path d="M1.42 9a15.91 15.91 0 0 1 4.7-2.88"></path>' +
                        '<path d="M8.53 16.11a6 6 0 0 1 6.95 0"></path>' +
                        '<line x1="12" y1="20" x2="12.01" y2="20"></line>' +
                    '</svg>' +
                '</div>' +
                '<h3 class="apt-off-title">İnternet Bağlantısı Kesildi</h3>' +
                '<p class="apt-off-desc">Ağ bağlantınız koptu. Bağlantı geri geldiğinde bu uyarı otomatik olarak kapanacaktır.</p>' +
                '<button type="button" id="apt-offline-retry" class="apt-off-btn">Tekrar Dene</button>' +
            '</div>';

        document.body.appendChild(el);
        var btn = document.getElementById('apt-offline-retry');
        if (btn) {
            btn.addEventListener('click', function () {
                if (navigator.onLine) {
                    hideOffline();
                    window.location.reload();
                }
            });
        }
        return el;
    }

    function showOffline() {
        var el = getOverlay();
        el.style.display = 'flex';
    }

    function hideOffline() {
        var el = document.getElementById(overlayId);
        if (el) el.style.display = 'none';
    }

    window.addEventListener('offline', showOffline);
    window.addEventListener('online', hideOffline);

    if (!navigator.onLine) {
        if (document.readyState === 'loading') {
            document.addEventListener('DOMContentLoaded', showOffline);
        } else {
            showOffline();
        }
    }
})();
