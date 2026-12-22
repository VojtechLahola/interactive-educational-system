// The editor sends the source of this function to a worker, so it cannot use anything outside itself.
export function startWorker() {
    const maxDepth = 2;
    const maxItems = 100;
    const maxWidth = 72;
    const startTimeout = self.setTimeout.bind(self);
    const startInterval = self.setInterval.bind(self);
    const clearTimer = self.clearTimeout.bind(self);
    const describe = error => Error.prototype.toString.call(error);
    const timers = new Set();
    let send, codeUrl, linesLeft, charactersLeft;

    self.addEventListener('message', ({ data, ports }) => {
        send = ports[0].postMessage.bind(ports[0]);
        codeUrl = data.url;
        linesLeft = data.limits.lines;
        charactersLeft = data.limits.characters;

        // Without these the code cannot flood the page around the limits or end the worker unnoticed.
        delete self.postMessage;
        delete self.close;

        try {
            importScripts(codeUrl);
        } finally {
            finishWhenIdle();
        }
    }, { once: true });

    self.addEventListener('error', event => {
        event.preventDefault();
        const line = event.filename === codeUrl && event.lineno ? ` (line ${event.lineno})` : '';
        print('error', describeError(event.error) + line);
    });

    self.addEventListener('unhandledrejection', event => {
        event.preventDefault();
        print('error', describeError(event.reason));
    });

    for (const method of ['log', 'info', 'debug', 'warn', 'error', 'dir', 'table']) {
        console[method] = (...values) =>
            print('log', values.map(value => typeof value === 'string' ? value : format(value)).join(' '));
    }

    self.setTimeout = (callback, delay, ...values) => {
        const id = startTimeout(() => {
            timers.delete(id);
            finishWhenIdle();
            callback(...values);
        }, delay);
        timers.add(id);
        return id;
    };

    self.setInterval = (callback, delay, ...values) => {
        const id = startInterval(callback, delay, ...values);
        timers.add(id);
        return id;
    };

    self.clearTimeout = self.clearInterval = id => {
        clearTimer(id);
        timers.delete(id);
        finishWhenIdle();
    };

    function finishWhenIdle() {
        startTimeout(() => {
            if (timers.size === 0) {
                send({ type: 'done' });
            }
        }, 100);
    }

    // Counts by hand because the code can replace methods such as slice and split.
    function print(type, text) {
        let shown = '';
        let index = 0;
        const isFull = linesLeft <= 0;
        while (index < text.length && linesLeft > 0 && charactersLeft > 0) {
            shown += text[index];
            charactersLeft--;
            if (text[index] === '\n') {
                linesLeft--;
            }
            index++;
        }

        if (!isFull) {
            send({ type, text: shown });
        }
        if (isFull || index < text.length) {
            send({ type: 'full' });
        }
        linesLeft--;
    }

    function describeError(error) {
        try {
            const text = error instanceof Error ? describe(error) : `Uncaught ${format(error)}`;
            return text.replace(/Failed to execute 'importScripts' on 'WorkerGlobalScope': /, '');
        } catch {
            return 'Error';
        }
    }

    function format(value, parents = []) {
        if (typeof value === 'string') {
            return quote(value);
        }
        if (typeof value === 'bigint') {
            return `${value}n`;
        }
        if (typeof value === 'function') {
            return formatFunction(value);
        }
        if (typeof value !== 'object' || value === null) {
            return Object.is(value, -0) ? '-0' : String(value);
        }
        if (parents.includes(value)) {
            return '[Circular]';
        }
        return formatObject(value, parents);
    }

    function quote(text) {
        const mark = !text.includes("'") ? "'" : !text.includes('"') ? '"' : '`';
        return mark + text.replaceAll('\\', '\\\\').replaceAll('\n', '\\n') + mark;
    }

    function formatFunction(value) {
        const isClass = /^class\b/.test(Function.prototype.toString.call(value));
        const kind = isClass ? 'class' : 'Function';
        return value.name ? `[${kind}${isClass ? '' : ':'} ${value.name}]` : `[${kind} (anonymous)]`;
    }

    function formatObject(value, parents) {
        if (value instanceof Error) {
            return describe(value);
        }
        if (value instanceof Date) {
            return isNaN(value) ? 'Invalid Date' : value.toISOString();
        }
        if (value instanceof RegExp) {
            return String(value);
        }

        const isArray = Array.isArray(value);
        const typeName = Object.getPrototypeOf(value)?.constructor?.name ?? 'Object';
        if (parents.length > maxDepth) {
            return `[${isArray ? 'Array' : typeName}]`;
        }

        const inner = [...parents, value];
        if (isArray) {
            return wrap('[', limitItems(value.length, i => i in value ? format(value[i], inner) : 'empty'), ']');
        }
        if (value instanceof Map) {
            const entries = [...value];
            const items = limitItems(entries.length, i => entries[i].map(part => format(part, inner)).join(' => '));
            return wrap(`Map(${value.size}) {`, items, '}');
        }
        if (value instanceof Set) {
            const entries = [...value];
            return wrap(`Set(${value.size}) {`, limitItems(entries.length, i => format(entries[i], inner)), '}');
        }

        const keys = Object.keys(value);
        const items = limitItems(keys.length, i => formatProperty(value, keys[i], inner));
        return wrap(typeName === 'Object' ? '{' : `${typeName} {`, items, '}');
    }

    function formatProperty(owner, key, parents) {
        const property = Object.getOwnPropertyDescriptor(owner, key);
        const name = /^[\p{L}_$][\p{L}\d_$]*$/u.test(key) ? key : quote(key);
        return `${name}: ${property.get || property.set ? '[Getter/Setter]' : format(property.value, parents)}`;
    }

    function limitItems(count, formatItem) {
        const items = Array.from({ length: Math.min(count, maxItems) }, (_, i) => formatItem(i));
        return count > maxItems ? [...items, `... ${count - maxItems} more`] : items;
    }

    function wrap(open, items, close) {
        if (items.length === 0) {
            return open + close;
        }

        const line = `${open} ${items.join(', ')} ${close}`;
        const isShort = line.length <= maxWidth && !line.includes('\n');
        const isPlainList = open === '[' && items.every(item => !/^[[{]/.test(item));
        return isShort || isPlainList
            ? line
            : `${open}\n  ${items.join(',\n').replaceAll('\n', '\n  ')}\n${close}`;
    }
}
