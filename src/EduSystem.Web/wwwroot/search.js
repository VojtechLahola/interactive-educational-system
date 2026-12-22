(() => {
    const typingDelay = 150;
    let timer, request, pressedOn;
    let isSearching = false, opensFirstResult = false;

    const find = id => document.getElementById(id);
    const dialog = () => find('search');
    const input = () => find('search-input');
    const options = () => [...find('search-results').children].flatMap(group => [...group.querySelectorAll('.option')]);
    const activeOption = () => find('search-results').querySelector('[aria-selected="true"]');

    function create(tag, className, text = '') {
        const element = document.createElement(tag);
        element.className = className;
        element.textContent = text;
        return element;
    }

    function open() {
        input().value = '';
        showHint();
        dialog().showModal();
        input().focus();
    }

    function startSearch() {
        stopSearch();
        isSearching = true;
        timer = setTimeout(search, typingDelay);
    }

    function stopSearch() {
        clearTimeout(timer);
        request?.abort();
        isSearching = opensFirstResult = false;
    }

    function show(messages, groups = [], status = '') {
        isSearching = false;
        find('search-message').replaceChildren(...messages);
        find('search-results').replaceChildren(...groups);
        find('search-status').textContent = status;
        input().setAttribute('aria-expanded', groups.length > 0);
        activate(options()[0]);
    }

    function showHint() {
        show([create('p', 'message muted', 'Try a word like loop, string or WriteLine.')]);
    }

    function showNothingFound(query) {
        const message = create('div', 'message');
        const text = `No lesson found for “${query}”.`;
        message.append(create('p', '', text), create('p', 'small muted', 'Try a shorter word.'));
        show([message], [], text);
    }

    function showError() {
        const text = 'Search does not work right now. Try again.';
        show([create('p', 'message form-error', text)], [], text);
    }

    function showResults(groups, query) {
        const words = getWordPattern(query);
        let count = 0;

        const elements = groups.map((group, index) => {
            const title = create('div', 'group-title small muted', group.title);
            title.id = `search-group-${index}`;
            const element = create('div', '');
            element.setAttribute('role', 'group');
            element.setAttribute('aria-labelledby', title.id);
            element.append(title, ...group.results.map(result => createOption(result, words, count++)));
            return element;
        });

        show([], elements, count === 1 ? '1 result' : `${count} results`);
    }

    function createOption(result, words, index) {
        const option = create('a', 'option');
        option.id = `search-option-${index}`;
        option.href = result.url;
        option.tabIndex = -1;
        option.setAttribute('role', 'option');

        const title = create('strong', '');
        title.append(...highlight(result.title, words));
        const excerpt = create('span', result.isCode ? 'excerpt small muted code' : 'excerpt small muted');
        excerpt.append(...highlight(result.excerpt, words));
        option.append(title, excerpt);
        return option;
    }

    function getWordPattern(query) {
        const words = query.split(/\s+/)
            .sort((a, b) => b.length - a.length)
            .map(word => word.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'));
        return new RegExp(`(${words.join('|')})`, 'i');
    }

    // Splitting by a group keeps the matches, they are at the odd places.
    function highlight(text, words) {
        return text.split(words).map((part, index) => index % 2 ? create('mark', '', part) : part);
    }

    function activate(option) {
        activeOption()?.setAttribute('aria-selected', 'false');
        if (option) {
            option.setAttribute('aria-selected', 'true');
            input().setAttribute('aria-activedescendant', option.id);
        } else {
            input().removeAttribute('aria-activedescendant');
        }
    }

    function move(step) {
        const all = options();
        if (all.length > 0) {
            const next = all.indexOf(activeOption()) + step;
            activate(all[(next + all.length) % all.length]);
            activeOption().scrollIntoView({ block: 'nearest' });
        }
    }

    // Enter can come before the results of the last typed letters.
    function openActive() {
        if (isSearching) {
            opensFirstResult = true;
        } else {
            activeOption()?.click();
        }
    }

    async function search() {
        const query = input().value.trim();
        const { signal } = request = new AbortController();
        try {
            const response = await fetch(`search?q=${encodeURIComponent(query)}`, { signal });
            if (!response.ok || response.redirected) {
                throw new Error(`Search failed with status ${response.status}.`);
            }

            const groups = await response.json();
            if (signal.aborted) {
                return;
            }

            if (groups.length > 0) {
                showResults(groups, query);
                if (opensFirstResult) {
                    openActive();
                }
            } else {
                showNothingFound(query);
            }
        } catch {
            if (!signal.aborted) {
                showError();
            }
        }
    }

    function isEditable(element) {
        return element.isContentEditable || element.matches('input, textarea, select');
    }

    function isShortcut(event) {
        if (event.altKey || event.shiftKey && event.key !== '/') {
            return false;
        }

        const hasModifier = event.ctrlKey || event.metaKey;
        return hasModifier
            ? event.key.toLowerCase() === 'k'
            : event.key === '/' && !isEditable(event.target);
    }

    document.addEventListener('keydown', event => {
        if (dialog() && isShortcut(event)) {
            event.preventDefault();
            if (!document.querySelector('dialog[open]')) {
                open();
            }
            return;
        }

        if (event.target.id !== 'search-input' || event.isComposing) {
            return;
        }

        if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
            event.preventDefault();
            move(event.key === 'ArrowDown' ? 1 : -1);
        } else if (event.key === 'Enter') {
            event.preventDefault();
            openActive();
        }
    });

    document.addEventListener('input', event => {
        if (event.target.id === 'search-input') {
            if (event.target.value.trim()) {
                startSearch();
            } else {
                stopSearch();
                showHint();
            }
        }
    });

    document.addEventListener('mousemove', event => {
        const option = event.target.closest('#search .option');
        if (option && option !== activeOption()) {
            activate(option);
        }
    });

    document.addEventListener('pointerdown', event => pressedOn = event.target);

    // Runs before Blazor handles the link, so the dialog is closed when the page changes.
    document.addEventListener('click', event => {
        if (event.target.closest('[data-search="open"]')) {
            open();
            return;
        }

        const isBackdrop = event.target === dialog() && pressedOn === dialog();
        const isLink = event.target.closest('#search .option') && !event.ctrlKey && !event.metaKey && !event.shiftKey;
        if (isBackdrop || isLink || event.target.closest('[data-search="close"]')) {
            dialog().close();
        }
    }, { capture: true });

    document.addEventListener('close', event => {
        if (event.target === dialog()) {
            stopSearch();
        }
    }, { capture: true });
})();
