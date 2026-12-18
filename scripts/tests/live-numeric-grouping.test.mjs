import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';
import test from 'node:test';
import assert from 'node:assert/strict';
import grouping from '../../src/App/Client/GoldEx.Client.Components/wwwroot/js/live-numeric-grouping.js';
const { formatEdit } = grouping;

test('groups while typing without converting money to floating point', () => {
    let text = '', caret = 0;
    for (const digit of '12345678') {
        const result = formatEdit(text + digit, caret + 1);
        text = result.value;
        caret = result.start;
        assert.equal(caret, text.length);
    }
    assert.equal(text, '12,345,678');
    assert.equal(formatEdit('99999999999999999.000123456789', 30).value,
        '99,999,999,999,999,999.000123456789');
});
test('normalizes Persian and Arabic numerals and Arabic decimal/grouping punctuation', () => {
    const text = '−۱۲٬٣۴۵٫٦٠';
    assert.deepEqual(formatEdit(text, text.length), { value: '-12,345.60', start: 10, end: 10 });
});
test('keeps selection in the middle after regrouping and preserves invalid amounts for validation', () => {
    assert.deepEqual(formatEdit('192,345', 2), { value: '192,345', start: 2, end: 2 });
    assert.deepEqual(formatEdit('129,3456', 3, 6), { value: '1,293,456', start: 4, end: 7 });
    assert.equal(formatEdit('12.2.3', 6).value, '12.2.3');
    assert.equal(formatEdit('12e3', 4).value, '12e3');
    assert.equal(formatEdit('1234.', 5).value, '1,234.');
});


test('delegated listener is idempotent, ignores unmarked inputs and lets Backspace cross grouping commas', () => {
    const handlers = new Map();
    class Input {
        constructor(marked, value, pos) {
            this.marked = marked;
            this.value = value;
            this.type = 'text';
            this.setSelectionRange(pos, pos);
        }
        closest() { return this.marked; }
        setSelectionRange(start, end, direction) {
            Object.assign(this, { selectionStart: start, selectionEnd: end, selectionDirection: direction });
        }
    }
    const vm = {};
    vm.HTMLInputElement = Input;
    vm.document = { addEventListener(event, handler, capture) {
        assert.equal(capture, true);
        assert.equal(handlers.has(event), false);
        handlers.set(event, handler);
    }};
    const source = readFileSync(new URL('../../src/App/Client/GoldEx.Client.Components/wwwroot/js/live-numeric-grouping.js', import.meta.url), 'utf8');
    runInNewContext(source, vm);
    runInNewContext(source, vm);
    const unmarked = new Input(false, '1234', 4);
    handlers.get('input')({ target: unmarked });
    assert.equal(unmarked.value, '1234');
    const target = new Input(true, '12,345', 3);
    handlers.get('beforeinput')({ target, cancelable: true, inputType: 'deleteContentBackward' });
    assert.equal(target.selectionStart, 2);
    // Model the browser's default Backspace before the captured input event.
    target.value = '1,345';
    target.setSelectionRange(1, 1);
    handlers.get('input')({ target });
    assert.equal(target.value, '1,345');
    assert.equal(target.selectionStart, 1);
});
