/*
 * RISE – Runtime configuration.
 * The API base URL can be changed from Settings or by an installer without editing source files.
 * If the stored URL is unreachable, fall back to the default localhost:5000.
 */
(function () {
    const DEFAULT_API_BASE = "http://localhost:5000";
    const STORAGE_KEY = "rise_api_base";
    let configured = null;
    try { configured = localStorage.getItem(STORAGE_KEY); } catch {}
    const candidate = (configured || DEFAULT_API_BASE).replace(/\/$/, "");

    // Warn if the page is opened directly as a file (file://) instead of through the API server.
    if (window.location.protocol === "file:") {
        console.warn(
            "RISE: Page opened via file://. API calls will be blocked by CORS. " +
            "Open the app through the API server instead: http://localhost:5000/index.html"
        );
    }

    async function testConnection(baseUrl) {
        try {
            const controller = new AbortController();
            const timeout = setTimeout(() => controller.abort(), 3000);
            const res = await fetch(`${baseUrl}/api/auth/admin-exists`, {
                method: "GET",
                signal: controller.signal,
                cache: "no-cache"
            });
            clearTimeout(timeout);
            // 401 means the API is up but needs auth; treat as reachable.
            return res.ok || res.status === 401;
        } catch {
            return false;
        }
    }

    (async function init() {
        let working = candidate;
        if (!(await testConnection(candidate))) {
            working = DEFAULT_API_BASE;
            try { localStorage.setItem(STORAGE_KEY, working); } catch {}
        }
        window.RISE_API_BASE = working.replace(/\/$/, "");
    })();

    window.RISE_setApiBase = function (url) {
        const clean = String(url || "").trim().replace(/\/$/, "");
        if (!/^https?:\/\//i.test(clean)) return false;
        localStorage.setItem(STORAGE_KEY, clean);
        window.RISE_API_BASE = clean;
        return true;
    };
})();
