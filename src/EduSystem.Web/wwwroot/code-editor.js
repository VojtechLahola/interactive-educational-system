import { startWorker } from './code-worker.js';

const timeLimit = 3000;
const limits = { lines: 200, characters: 10000 };

const sandboxPage = `<!DOCTYPE html>
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline' blob:; worker-src blob:">
<script>(${startSandbox})()</script>`;

let currentRun = null;
let runCount = 0;
let path = location.pathname;

// Runs inside the sandboxed iframe, which has its own origin and no network.
function startSandbox() {
    window.addEventListener('message', ({ source, origin, data }) => {
        if (source !== parent) {
            return;
        }

        const createUrl = script => URL.createObjectURL(new Blob([script], { type: 'text/javascript' }));
        const { port1, port2 } = new MessageChannel();
        port1.onmessage = event => parent.postMessage({ ...event.data, run: data.run }, origin);

        const worker = new Worker(createUrl(data.workerScript));
        worker.postMessage({ url: createUrl(data.code), limits: data.limits }, [port2]);
    }, { once: true });
}

function run(editor) {
    stop();
    const output = editor.querySelector('[data-output]');
    const frame = document.createElement('iframe');
    const thisRun = { id: ++runCount, editor, output, frame, prints: 0 };
    currentRun = thisRun;

    output.replaceChildren();
    editor.setAttribute('aria-busy', 'true');

    frame.hidden = true;
    frame.title = 'Code runner';
    frame.setAttribute('sandbox', 'allow-scripts');
    frame.srcdoc = sandboxPage;
    frame.addEventListener('load', () => {
        startTimer(thisRun);
        frame.contentWindow.postMessage({
            run: thisRun.id,
            code: editor.querySelector('textarea').value,
            workerScript: `(${startWorker})()`,
            limits
        }, '*');
    }, { once: true });
    editor.append(frame);
}

function startTimer(run) {
    run.timer = setTimeout(() => {
        print(run.output, 'The code ran too long and was stopped.', 'error');
        stop();
    }, timeLimit);
}

function stop() {
    if (currentRun) {
        clearTimeout(currentRun.timer);
        currentRun.frame.remove();
        currentRun.editor.removeAttribute('aria-busy');
        currentRun = null;
    }
}

function reset(editor) {
    stop();
    const textarea = editor.querySelector('textarea');
    textarea.value = textarea.defaultValue;
    editor.querySelector('[data-output]').replaceChildren();
}

function print(output, text, style) {
    const line = document.createElement('div');
    line.className = style;
    line.textContent = text || '\n';
    output.append(line);
}

function receive({ source, data }) {
    if (!currentRun || source !== currentRun.frame.contentWindow || data?.run !== currentRun.id) {
        return;
    }

    const { output } = currentRun;
    if (data.type === 'done') {
        if (currentRun.prints === 0) {
            print(output, 'Nothing was printed.', 'note');
        }
        stop();
    } else if (data.type === 'full' || currentRun.prints >= limits.lines) {
        print(output, 'The output is too long. The rest is not shown.', 'note');
        stop();
    } else {
        currentRun.prints++;
        print(output, String(data.text), data.type === 'error' ? 'error' : 'text');
    }
}

window.addEventListener('message', receive);

document.addEventListener('click', event => {
    const editor = event.target.closest('[data-code-editor]');
    if (event.target.closest('[data-run]')) {
        run(editor);
    } else if (event.target.closest('[data-reset]')) {
        reset(editor);
    }
});

document.addEventListener('keydown', event => {
    if (event.key === 'Enter' && (event.ctrlKey || event.metaKey) && event.target.matches('[data-code-editor] textarea')) {
        event.preventDefault();
        run(event.target.closest('[data-code-editor]'));
    }
});

// Enhanced navigation reuses the elements, so the edited text would stay in the next lesson.
Blazor.addEventListener('enhancedload', () => {
    if (currentRun && !currentRun.frame.isConnected) {
        stop();
    }

    const editor = document.querySelector('[data-code-editor]');
    if (editor && location.pathname !== path) {
        reset(editor);
    }
    path = location.pathname;
});
