(() => {
    const pause = 2000;
    const sentAt = new WeakMap();

    // A double click would send the form twice, and the second answer would replace the first one.
    document.addEventListener('submit', event => {
        const now = Date.now();
        if (now - sentAt.get(event.target) < pause) {
            event.preventDefault();
        } else {
            sentAt.set(event.target, now);
        }
    });
})();
