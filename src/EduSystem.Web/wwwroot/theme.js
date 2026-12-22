(() => {
    const root = document.documentElement;
    const groundColors = { light: '#f1e6ee', dark: '#1d101c' };

    function savedTheme() {
        try {
            const theme = localStorage.getItem('theme');
            return theme in groundColors ? theme : 'system';
        } catch {
            return 'system';
        }
    }

    function saveTheme(theme) {
        try {
            localStorage.setItem('theme', theme);
        } catch {
            // Private windows can block the storage, the theme then lasts until the next page.
        }
    }

    function applyTheme(theme) {
        if (theme === 'system') {
            delete root.dataset.theme;
        } else {
            root.dataset.theme = theme;
        }

        for (const meta of document.querySelectorAll('meta[name="theme-color"]')) {
            const systemTheme = meta.media.includes('dark') ? 'dark' : 'light';
            meta.content = groundColors[theme] ?? groundColors[systemTheme];
        }
    }

    function checkPicker() {
        const option = document.querySelector(`input[name="theme"][value="${savedTheme()}"]`);
        if (option) {
            option.checked = true;
        }
    }

    applyTheme(savedTheme());

    // Enhanced navigation copies the attributes of <html> from the server and drops the theme.
    new MutationObserver(() => {
        if (root.dataset.theme === undefined && savedTheme() !== 'system') {
            applyTheme(savedTheme());
        }
    }).observe(root, { attributeFilter: ['data-theme'] });

    document.addEventListener('change', event => {
        if (event.target.name === 'theme') {
            saveTheme(event.target.value);
            applyTheme(event.target.value);
        }
    });

    window.addEventListener('storage', event => {
        if (event.key === 'theme') {
            applyTheme(savedTheme());
            checkPicker();
        }
    });

    window.addEventListener('pageshow', checkPicker);
    document.addEventListener('DOMContentLoaded', () => {
        checkPicker();
        Blazor.addEventListener('enhancedload', checkPicker);
    });
})();
