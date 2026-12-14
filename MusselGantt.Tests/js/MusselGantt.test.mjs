import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import {
    band, hiddenRows, shiftRange, clampShift, revealShift, visibleRange, covers, windowFor, anchoredTop,
    weekday, createCalendar, moveDates, moveTo, startDates, finishDates, progressAt, donePosition, formatDate, fill,
    keyName, commandKey, pathPoints, polylineDistance, linkType, typeEnds, connectReason, nextMenuIndex, edgeScroll, aimAxis,
    reorderBoundary, reorderLevel, fillTarget, runAt, workingSteps, shiftDates, indicatorSide,
    dateParts, dayNumber, monthGrid, formatYearMonth, formatEditDate, parseClipboard, toTsv, splitList, assignedUnits, nextIndex, filterItems, currentItem,
    canDrawAt, createTimeCalendar, timeStep, shiftDays, moveTimes, moveTimeTo, shiftTimes, startTimes, finishTimes, newTimes,
    timeProgressAt, timeDonePosition, formatDateTime, formatDuration, rowTops, unitTop, rowAtUnit, dayDonePosition, dayProgressAt, dayRangeTimes,
    recountTimes, shiftRangeTimes, dropAmount, dropRange, parseColor, hexColor, exportPaint, exportOpacity, hatchPath, insetBox
} from '../../MusselGantt/wwwroot/MusselGantt.js';

const scale = JSON.parse(readFileSync(new URL('./fixtures/scale.json', import.meta.url), 'utf8'));
const limits = scale.limits;
const schedule = JSON.parse(readFileSync(new URL('./fixtures/schedule.json', import.meta.url), 'utf8'));
const hours = JSON.parse(readFileSync(new URL('./fixtures/hours.json', import.meta.url), 'utf8'));
const first = 739914;
const at = (dayNumber, hour, minute = 0) => (dayNumber * 1440) + (hour * 60) + minute;
const day = (y, m, d) => 739921 + Math.round((Date.UTC(y, m - 1, d) - Date.UTC(2026, 10, 2)) / 86400000);

test('bands follow the same day widths as the C# code', () => {
    for (const item of scale.bands) {
        assert.equal(band(item.width, limits), item.band, `width ${item.width}`);
    }
});

test('zooming out past a limit hides the rows whose unit changes', () => {
    assert.deepEqual(hiddenRows(24, 18, limits), { lower: true, upper: false });
    assert.deepEqual(hiddenRows(24, 21, limits), { lower: false, upper: false });
    assert.deepEqual(hiddenRows(8, 4, limits), { lower: true, upper: true });
    assert.deepEqual(hiddenRows(4, 1, limits), { lower: true, upper: false });
});

test('zooming in never hides a row', () => {
    assert.deepEqual(hiddenRows(4, 30, limits), { lower: false, upper: false });
});

test('the table columns shift only by the part that does not fit', () => {
    assert.equal(shiftRange(856, 510), 346);
    assert.equal(shiftRange(400, 510), 0);
    assert.equal(clampShift(-20, 346), 0);
    assert.equal(clampShift(500, 346), 346);
});

test('a hidden cell comes into view with the least shift', () => {
    assert.equal(revealShift(0, 600, 100, 510), 190);
    assert.equal(revealShift(300, 100, 100, 510), 100);
    assert.equal(revealShift(100, 200, 100, 510), 100);
    assert.equal(revealShift(0, 0, 800, 510), 0);
});

test('the visible range is counted in rows and days', () => {
    const range = visibleRange({ top: 280, height: 560, left: 240, width: 464, rowHeight: 28, dayWidth: 24, rows: 100, days: 50 });

    assert.deepEqual(range, { first: 10, last: 29, dayFirst: 10, dayLast: 29 });
});

test('the visible range stops at the last row and day', () => {
    const range = visibleRange({ top: 0, height: 1000, left: 0, width: 2000, rowHeight: 28, dayWidth: 24, rows: 5, days: 10 });

    assert.deepEqual(range, { first: 0, last: 4, dayFirst: 0, dayLast: 9 });
});

test('tall rows move the rows below them and the rows found by position', () => {
    const tops = rowTops('1:3,4:2', 6);

    assert.deepEqual(tops, [0, 1, 4, 5, 6, 8, 9]);
    assert.deepEqual([0, 1, 2, 6, 7, -1].map(row => unitTop(tops, row)), [0, 1, 4, 9, 10, -1]);
    assert.deepEqual([0, 1, 3.9, 4, 7.5, 9, 10.5, -0.5].map(unit => rowAtUnit(tops, unit)), [0, 1, 1, 2, 4, 6, 7, -1]);
    assert.equal(rowTops(undefined, 6), null);
    assert.deepEqual([unitTop(null, 3), rowAtUnit(null, 3.5)], [3, 3]);
});

test('the visible range counts tall rows by their height', () => {
    const range = visibleRange({ top: 56, height: 140, left: 0, width: 240, rowHeight: 28, dayWidth: 24, rows: 6, days: 50, tops: rowTops('1:3,4:2', 6) });

    assert.deepEqual(range, { first: 1, last: 4, dayFirst: 0, dayLast: 9 });
});

test('the drawn window adds a screen of rows and a screen of days', () => {
    const window = windowFor({ first: 30, last: 49, dayFirst: 30, dayLast: 49 });

    assert.deepEqual(window, { first: 10, last: 69, dayFirst: 10, dayLast: 69 });
    assert.ok(covers(window, { first: 30, last: 49, dayFirst: 30, dayLast: 49 }));
    assert.ok(!covers(window, { first: 30, last: 70, dayFirst: 30, dayLast: 49 }));
});

test('the active row keeps its height in the view when the filter changes the rows', () => {
    assert.equal(anchoredTop(3000, 110, 40, 30, 600), 900);
    assert.equal(anchoredTop(900, 40, 110, 30, 600), 3000);
    assert.equal(anchoredTop(3000, 110, 5, 30, 600), 0);
});

test('an active row outside the view comes to the nearest edge and without one the view goes to the top', () => {
    assert.equal(anchoredTop(3000, 50, 40, 30, 600), 1200);
    assert.equal(anchoredTop(0, 100, 40, 30, 600), 630);
    assert.equal(anchoredTop(3000, -1, 40, 30, 600), 1200);
    assert.equal(anchoredTop(3000, 110, -1, 30, 600), 0);
    assert.equal(anchoredTop(3000, -1, -1, 30, 600), 0);
});

test('working days match the C# calendar', () => {
    for (const item of schedule.calendars) {
        const calendar = createCalendar(item);
        item.working.forEach((working, index) => {
            assert.equal(calendar.isWorking(first + index), working, `${item.name} day ${index}`);
        });
        for (const [start, count, result] of item.adds) {
            assert.equal(calendar.add(start, count), result, `${item.name} add ${start} ${count}`);
        }
    }
});

test('moving keeps the working days like the C# code', () => {
    for (const item of schedule.calendars) {
        const calendar = createCalendar(item);
        for (const [start, finish, to, expected] of item.moves) {
            assert.equal(moveTo(calendar, { start, finish }, to).finish, expected, `${item.name} ${start}-${finish} to ${to}`);
        }
    }
});

test('the done edge matches the C# bars', () => {
    for (const item of schedule.calendars) {
        const calendar = createCalendar(item);
        for (const [start, finish, progress, expected] of item.done) {
            assert.ok(Math.abs(donePosition(calendar, { start, finish }, progress) - expected) < 1e-6, `${item.name} ${start}-${finish} ${progress}%`);
        }
    }
});

test('dates are written like the table cells', () => {
    for (const item of schedule.dates) {
        for (const [value, expected] of item.samples) {
            assert.equal(formatDate(value, item.texts), expected, `${item.culture} ${value}`);
        }

        for (const [value, expected] of item.edits) {
            assert.equal(formatEditDate(value, item.texts), expected, `${item.culture} ${value}`);
        }
    }
});

test('day numbers start on a Monday', () => {
    assert.equal(weekday(0), 1);
    assert.equal(weekday(day(2026, 11, 29)), 0);
    assert.equal(first, day(2026, 10, 26));
});

test('a moved bar lands on the nearest working day in the direction of the move', () => {
    const calendar = createCalendar({ off: [0, 6], days: [] });
    const task = { start: day(2026, 11, 2), finish: day(2026, 11, 4) };
    assert.deepEqual(moveDates(calendar, task, 5, false), { start: day(2026, 11, 9), finish: day(2026, 11, 11) });
    assert.deepEqual(moveDates(calendar, task, -2, false), { start: day(2026, 10, 30), finish: day(2026, 11, 3) });
    assert.deepEqual(moveDates(calendar, task, 4, false), { start: day(2026, 11, 6), finish: day(2026, 11, 10) });
    assert.deepEqual(moveDates(calendar, task, 5, true), { start: day(2026, 11, 7), finish: day(2026, 11, 9) });
    assert.deepEqual(moveDates(calendar, { ...task, milestone: true, finish: task.start }, 5, false), { start: day(2026, 11, 9), finish: day(2026, 11, 9) });
    assert.deepEqual(moveDates(calendar, task, 0, false), { start: task.start, finish: task.finish });
});

test('the ends snap to working days and never cross', () => {
    const calendar = createCalendar({ off: [0, 6], days: [] });
    const task = { start: day(2026, 11, 2), finish: day(2026, 11, 6) };
    assert.equal(startDates(calendar, task, day(2026, 10, 31), false).start, day(2026, 11, 2));
    assert.equal(startDates(calendar, task, day(2026, 11, 9), false).start, day(2026, 11, 6));
    assert.equal(startDates(calendar, task, day(2026, 10, 31), true).start, day(2026, 10, 31));
    assert.equal(finishDates(calendar, task, day(2026, 11, 8), false).finish, day(2026, 11, 6));
    assert.equal(finishDates(calendar, task, day(2026, 11, 1), false).finish, day(2026, 11, 2));
    assert.equal(finishDates(calendar, task, day(2026, 11, 8), true).finish, day(2026, 11, 8));
});

test('progress counts working days under the pointer', () => {
    const calendar = createCalendar({ off: [0, 6], days: [] });
    const task = { start: day(2026, 11, 5), finish: day(2026, 11, 10) };
    assert.equal(progressAt(calendar, task, task.start), 0);
    assert.equal(progressAt(calendar, task, day(2026, 11, 6)), 25);
    assert.equal(progressAt(calendar, task, day(2026, 11, 7) + 0.5), 50);
    assert.equal(progressAt(calendar, task, day(2026, 11, 8) + 0.9), 50);
    assert.equal(progressAt(calendar, task, day(2026, 11, 9) + 0.5), 63);
    assert.equal(progressAt(calendar, task, day(2026, 11, 20)), 100);
    assert.equal(progressAt(calendar, task, day(2026, 11, 1)), 0);
    for (const progress of [0, 25, 50, 75, 100]) {
        assert.equal(progressAt(calendar, task, donePosition(calendar, task, progress)), progress);
    }
});

test('formats fill numbered places', () => {
    assert.equal(fill('{0}({1})', '11/2', 'Mo'), '11/2(Mo)');
    assert.equal(fill('{1} {0}', 'a', 'b'), 'b a');
    assert.equal(fill('{{0}} {0}', 'x'), '{0} x');
});

test('keys are named from the physical key', () => {
    assert.equal(keyName({ key: 'z', code: 'KeyZ', ctrlKey: true }, false), 'Ctrl+Z');
    assert.equal(keyName({ key: 'Z', code: 'KeyZ', ctrlKey: true, shiftKey: true }, false), 'Ctrl+Shift+Z');
    assert.equal(keyName({ key: 'y', code: 'KeyZ', ctrlKey: true }, false), 'Ctrl+Z');
    assert.equal(keyName({ key: 'ArrowRight', code: 'ArrowRight', altKey: true }, false), 'Alt+ArrowRight');
    assert.equal(keyName({ key: '+', code: 'Equal', altKey: true, shiftKey: true }, false), 'Alt+Shift+Plus');
    assert.equal(keyName({ key: '=', code: 'Equal', ctrlKey: true }, false), 'Ctrl+Plus');
    assert.equal(keyName({ key: '-', code: 'NumpadSubtract', altKey: true, shiftKey: true }, false), 'Alt+Shift+Minus');
    assert.equal(keyName({ key: '*', code: 'NumpadMultiply', altKey: true, shiftKey: true }, false), 'Alt+Shift+Multiply');
    assert.equal(keyName({ key: 'F2', code: 'F2', shiftKey: true }, false), 'Shift+F2');
    assert.equal(keyName({ key: ' ', code: 'Space', shiftKey: true }, false), 'Shift+Space');
    assert.equal(keyName({ key: 'z', code: 'KeyZ', metaKey: true }, true), 'Ctrl+Z');
    assert.equal(keyName({ key: 'z', code: 'KeyZ', ctrlKey: true }, true), null);
    assert.equal(keyName({ key: 'Shift', code: 'ShiftLeft', shiftKey: true }, false), null);
});

test('command keys ignore the shift of plus and minus', () => {
    assert.equal(commandKey('Alt+Shift+Plus'), 'alt+plus');
    assert.equal(commandKey('Alt+Plus'), 'alt+plus');
    assert.equal(commandKey('Ctrl+Shift+Z'), 'ctrl+shift+z');
    assert.equal(commandKey('Alt+Shift+Multiply'), 'alt+multiply');
});

test('lines are hit near their segments', () => {
    const points = pathPoints('M10 14H22V70H40');
    assert.deepEqual(points, [{ x: 10, y: 14 }, { x: 22, y: 14 }, { x: 22, y: 70 }, { x: 40, y: 70 }]);
    assert.equal(polylineDistance(points, 16, 18), 4);
    assert.equal(polylineDistance(points, 30, 70), 0);
    assert.ok(polylineDistance(points, 60, 40) > 5);
    assert.deepEqual(pathPoints('M1.5 2.25H-3.5'), [{ x: 1.5, y: 2.25 }, { x: -3.5, y: 2.25 }]);
});

test('the dependency type follows the ends', () => {
    assert.equal(linkType('finish', 'start'), 0);
    assert.equal(linkType('start', 'start'), 1);
    assert.equal(linkType('finish', 'finish'), 2);
    assert.equal(linkType('start', 'finish'), 3);
    for (let type = 0; type < 4; type++) {
        const ends = typeEnds(type);
        assert.equal(linkType(ends.from, ends.to), type);
    }
});

test('targets that cannot be connected give their reason', () => {
    const texts = { reasons: { selfOrFamily: '{0} is family', cycle: 'cycle', groupSuccessor: 'group', notAllowed: 'not allowed' } };
    const targets = { targets: { a: 'selfOrFamily', b: 'cycle' }, numbers: { a: '3' } };
    assert.equal(connectReason(targets, 'a', 0, false, 15, texts), '3 is family');
    assert.equal(connectReason(targets, 'b', 0, false, 15, texts), 'cycle');
    assert.equal(connectReason(targets, 'c', 2, true, 15, texts), 'group');
    assert.equal(connectReason(targets, 'c', 0, true, 15, texts), null);
    assert.equal(connectReason(targets, 'c', 0, false, 11, texts), 'not allowed');
    assert.equal(connectReason(null, 'c', 0, false, 15, texts), null);
});

test('menu keys skip separators and disabled items', () => {
    const entries = [{ name: 'Cut', enabled: false }, { name: 'Copy', enabled: true }, { name: '' }, { name: 'Delete', enabled: true }];
    assert.equal(nextMenuIndex(entries, -1, 1), 1);
    assert.equal(nextMenuIndex(entries, 1, 1), 3);
    assert.equal(nextMenuIndex(entries, 3, 1), 1);
    assert.equal(nextMenuIndex(entries, -1, -1), 3);
});

test('the edges scroll faster the deeper the pointer goes', () => {
    assert.equal(edgeScroll(500, 100, 900), 0);
    assert.equal(edgeScroll(120, 100, 900), -8);
    assert.equal(edgeScroll(90, 100, 900), -16);
    assert.equal(edgeScroll(880, 100, 900), 8);
});

test('an edge scrolls only after the pointer has been away from it or moves toward it', () => {
    const away = { ready: false, from: null };
    assert.equal(aimAxis(away, -8, 120, 4), 0);
    assert.equal(aimAxis(away, -4, 130, 4), 0);
    assert.equal(aimAxis(away, 0, 150, 4), 0);
    assert.equal(aimAxis(away, -8, 120, 4), -8);

    const toward = { ready: false, from: null };
    assert.equal(aimAxis(toward, 8, 880, 4), 0);
    assert.equal(aimAxis(toward, 9, 883, 4), 0);
    assert.equal(aimAxis(toward, 10, 884, 4), 10);
    assert.equal(aimAxis(toward, 6, 872, 4), 6);
});

test('the edge aim starts over where the drag does not scroll', () => {
    const aim = { ready: false, from: null };
    assert.equal(aimAxis(aim, 0, 500, 8), 0);
    assert.equal(aimAxis(aim, null, 50, 8), 0);
    assert.equal(aimAxis(aim, -16, 90, 8), 0);
    assert.equal(aimAxis(aim, null, 50, 8), 0);
    assert.equal(aimAxis(aim, -16, 95, 8), 0);
    assert.equal(aimAxis(aim, -16, 88, 8), 0);
    assert.equal(aimAxis(aim, -16, 87, 8), -16);
});

test('the drop line snaps to the nearest row boundary between the first and the last shown boundary', () => {
    assert.equal(reorderBoundary(44, 20, 0, 10), 2);
    assert.equal(reorderBoundary(51, 20, 0, 10), 3);
    assert.equal(reorderBoundary(-30, 20, 1, 10), 1);
    assert.equal(reorderBoundary(500, 20, 0, 10), 10);
});

test('the fill range runs from the selection to the row under the pointer, only up or down', () => {
    const source = { top: 3, bottom: 4 };
    assert.deepEqual(fillTarget(source, 7, 0, 20), { top: 5, bottom: 7, down: true });
    assert.deepEqual(fillTarget(source, 1, 0, 20), { top: 1, bottom: 2, down: false });
    assert.equal(fillTarget(source, 3, 0, 20), null);
    assert.equal(fillTarget(source, 4, 0, 20), null);
});

test('the fill range stops at the first task row and at the limit below', () => {
    const source = { top: 3, bottom: 4 };
    assert.deepEqual(fillTarget(source, -5, 1, 20), { top: 1, bottom: 2, down: false });
    assert.deepEqual(fillTarget(source, 99, 0, 20), { top: 5, bottom: 20, down: true });
    assert.equal(fillTarget(source, 9, 0, 4), null);
    assert.equal(fillTarget({ top: 1, bottom: 1 }, 0, 1, 20), null);
});

test('the drop line takes the level of the row above and goes one level in below an expanded group', () => {
    assert.equal(reorderLevel(1, false), 0);
    assert.equal(reorderLevel(1, true), 1);
    assert.equal(reorderLevel(3, false), 2);
    assert.equal(reorderLevel(3, true), 3);
});

test('the indicator points to the side where the whole bar is out of view', () => {
    assert.equal(indicatorSide(0, 40, 100, 300), 'left');
    assert.equal(indicatorSide(60, 100, 100, 300), 'left');
    assert.equal(indicatorSide(60, 101, 100, 300), null);
    assert.equal(indicatorSide(150, 200, 100, 300), null);
    assert.equal(indicatorSide(0, 400, 100, 300), null);
    assert.equal(indicatorSide(299, 340, 100, 300), null);
    assert.equal(indicatorSide(300, 340, 100, 300), 'right');
    assert.equal(indicatorSide(500, 540, 100, 300), 'right');
    assert.equal(indicatorSide(0, 40, 100, 100), null);
});

test('the run that holds a row is found in the sorted runs', () => {
    const refused = [{ from: 1, to: 3, reason: 'inside' }, { from: 6, to: 6, reason: 'linked' }, { from: 8, to: 12, reason: 'cycle' }];
    const reason = row => runAt(refused, row)?.reason ?? null;
    assert.equal(reason(-1), null);
    assert.equal(reason(0), null);
    assert.equal(reason(1), 'inside');
    assert.equal(reason(3), 'inside');
    assert.equal(reason(4), null);
    assert.equal(reason(6), 'linked');
    assert.equal(reason(7), null);
    assert.equal(reason(8), 'cycle');
    assert.equal(reason(12), 'cycle');
    assert.equal(reason(13), null);
    assert.equal(runAt([], 0), null);
    assert.equal(runAt(undefined, 0), null);
});

test('the moved bars shift by the working days the grabbed bar moved and keep their working days', () => {
    const calendar = createCalendar({ off: [0, 6], days: [day(2026, 11, 11), 1] });
    assert.equal(workingSteps(calendar, day(2026, 11, 2), day(2026, 11, 9)), 5);
    assert.equal(workingSteps(calendar, day(2026, 11, 9), day(2026, 11, 2)), -5);
    assert.equal(workingSteps(calendar, day(2026, 11, 9), day(2026, 11, 13)), 3);
    assert.equal(workingSteps(calendar, day(2026, 11, 6), day(2026, 11, 6)), 0);
    const task = { start: day(2026, 11, 4), finish: day(2026, 11, 5) };
    assert.deepEqual(shiftDates(calendar, task, 3, 99, false), { start: day(2026, 11, 9), finish: day(2026, 11, 10) });
    assert.deepEqual(shiftDates(calendar, task, 4, 99, false), { start: day(2026, 11, 10), finish: day(2026, 11, 12) });
    assert.deepEqual(shiftDates(calendar, task, -2, 99, false), { start: day(2026, 11, 2), finish: day(2026, 11, 3) });
    assert.deepEqual(shiftDates(calendar, { start: day(2026, 11, 7), finish: day(2026, 11, 9) }, 0, 99, false), { start: day(2026, 11, 7), finish: day(2026, 11, 9) });
    assert.deepEqual(shiftDates(calendar, { ...task, milestone: true, finish: task.start }, 4, 99, false), { start: day(2026, 11, 10), finish: day(2026, 11, 10) });
    assert.deepEqual(shiftDates(calendar, { group: true, start: day(2026, 11, 2), finish: day(2026, 11, 6) }, 4, 99, false), { start: day(2026, 11, 6), finish: day(2026, 11, 10) });
    assert.deepEqual(shiftDates(calendar, task, 3, 6, true), { start: day(2026, 11, 10), finish: day(2026, 11, 11) });
});

test('day numbers from dates match the C# day numbers', () => {
    assert.equal(dayNumber(2026, 11, 2), day(2026, 11, 2));
    assert.equal(dayNumber(2024, 2, 29), day(2024, 2, 29));
    assert.equal(dayNumber(1, 1, 1), 0);
    assert.deepEqual(dateParts(dayNumber(2027, 1, 4)), dateParts(day(2027, 1, 4)));
});

test('the month grid starts on the week start and holds six weeks', () => {
    const monday = monthGrid(2026, 11, 1);
    const sunday = monthGrid(2026, 11, 0);
    assert.equal(monday.length, 42);
    assert.equal(monday[0], day(2026, 10, 26));
    assert.equal(monday[41], day(2026, 12, 6));
    assert.equal(sunday[0], day(2026, 11, 1));
    assert.equal(weekday(sunday[0]), 0);
});

test('the year and month title fills the year, the month and the month name', () => {
    const texts = { abbreviatedMonthNames: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'] };
    assert.equal(formatYearMonth('{2} {0}', 2026, 11, texts), 'Nov 2026');
    assert.equal(formatYearMonth('{0}/{1}', 2026, 3, texts), '2026/3');
    assert.equal(formatYearMonth(null, 2027, 1, null), '2027/1');
});

test('edit dates follow the edit pattern and keep its separators', () => {
    assert.equal(formatEditDate(day(2026, 11, 5), { editDatePattern: "yyyy'/'MM'/'dd", datePattern: 'yyyy-MM-dd', dateSeparator: '-' }), '2026/11/05');
    assert.equal(formatEditDate(day(2026, 11, 5), { editDatePattern: "M'/'d'/'yyyy", dateSeparator: '/' }), '11/5/2026');
    assert.equal(formatEditDate(day(2026, 11, 5), { editDatePattern: 'dd.MM.yyyy', dateSeparator: '.' }), '05.11.2026');
});

test('clipboard text splits on tabs and line breaks and reads quoted cells', () => {
    assert.deepEqual(parseClipboard('a\tb\r\nc\td\r\n'), [['a', 'b'], ['c', 'd']]);
    assert.deepEqual(parseClipboard('a\nb\rc'), [['a'], ['b'], ['c']]);
    assert.deepEqual(parseClipboard('"x\ty"\t"line\nbreak"\t"say ""hi"""'), [['x\ty', 'line\nbreak', 'say "hi"']]);
    assert.deepEqual(parseClipboard('a\t\tb'), [['a', '', 'b']]);
    assert.deepEqual(parseClipboard('"open\tcell'), [['"open', 'cell']]);
    assert.deepEqual(parseClipboard('"a"b\tc'), [['"a"b', 'c']]);
    assert.deepEqual(parseClipboard(''), []);
});

test('tab separated text quotes only the cells that need it and reads back the same', () => {
    const rows = [['plain', 'with\ttab'], ['"quoted', 'line\r\nbreak'], ['', 'x']];
    assert.equal(toTsv([['a', 'b']]), 'a\tb\r\n');
    assert.equal(toTsv([['"q"']]), '"""q"""\r\n');
    assert.deepEqual(parseClipboard(toTsv(rows)), rows);
});

test('lists split on every separator and drop empty names', () => {
    assert.deepEqual(splitList(' Kim, Lee;Park ,, ', [',', ';']), ['Kim', 'Lee', 'Park']);
    assert.deepEqual(splitList('Kim,Lee', null), ['Kim', 'Lee']);
    assert.deepEqual(splitList('', [',']), []);
});

test('the next index skips the rows that do not accept', () => {
    const editable = [true, false, false, true, true];
    assert.equal(nextIndex(5, 0, 1, i => editable[i]), 3);
    assert.equal(nextIndex(5, 3, -1, i => editable[i]), 0);
    assert.equal(nextIndex(5, 4, 1, i => editable[i]), -1);
    assert.equal(nextIndex(5, 0, -1, i => editable[i]), -1);
});

test('list items filter by prefix first in any case and width', () => {
    const items = ['Auto', 'Manual', 'Semimanual'];
    assert.deepEqual(filterItems(items, ' ma '), ['Manual', 'Semimanual']);
    assert.deepEqual(filterItems(items, 'ＭＡ'), ['Manual', 'Semimanual']);
    assert.deepEqual(filterItems(items, ''), items);
    assert.deepEqual(filterItems(items, 'x'), []);
});

test('the checked resources keep the units written after their names', () => {
    const units = assignedUnits('kim[50%]; Team [A], Park［30％］, Kim, Lee', [',', ';'], ['Kim', 'Lee', 'Team [A]', 'Park']);
    assert.deepEqual([...units], [['KIM', '[50%]'], ['TEAM [A]', ''], ['PARK', '［30％］'], ['LEE', '']]);
    assert.deepEqual([...assignedUnits('Team [A][200%]', [','], ['Team [A]'])], [['TEAM [A]', '[200%]']]);
    assert.deepEqual([...assignedUnits('[50%]', [','], [])], [['[50%]', '']]);
});

test('the current item matches the whole text in any case and width', () => {
    assert.equal(currentItem(['Auto', 'Manual'], ' manual '), 1);
    assert.equal(currentItem(['Auto', 'Manual'], 'ＡＵＴＯ'), 0);
    assert.equal(currentItem(['Auto', 'Manual'], 'Man'), -1);
});

test('a canvas that draws the probe pixel can hold the image', () => {
    const pixels = new Map();
    const context = {
        fillStyle: '',
        fillRect(x, y) { pixels.set(`${x},${y}`, this.fillStyle); },
        clearRect(x, y) { pixels.delete(`${x},${y}`); },
        getImageData(x, y) { return { data: pixels.get(`${x},${y}`) === '#010203' ? [1, 2, 3, 255] : [0, 0, 0, 0] }; },
    };
    assert.equal(canDrawAt(context, 99, 49), true);
    assert.equal(pixels.size, 0);
});

test('a canvas beyond the limits of the browser is too large, whether the probe pixel stays empty or reading it throws', () => {
    const context = (getImageData) => ({ fillStyle: '', fillRect() { }, clearRect() { }, getImageData });
    assert.equal(canDrawAt(context(() => ({ data: [0, 0, 0, 0] })), 70000, 0), false);
    assert.equal(canDrawAt(context(() => { throw new Error('NS_ERROR_FAILURE'); }), 70000, 0), false);
});

test('hex and rgb colors are read with their alpha', () => {
    assert.deepEqual(parseColor('#ABC'), { r: 170, g: 187, b: 204, a: 1 });
    assert.deepEqual(parseColor('#11223380'), { r: 17, g: 34, b: 51, a: 128 / 255 });
    assert.deepEqual(parseColor('rgb(154, 103, 0)'), { r: 154, g: 103, b: 0, a: 1 });
    assert.deepEqual(parseColor('rgba(10, 20, 30, 0.5)'), { r: 10, g: 20, b: 30, a: 0.5 });
    assert.deepEqual(parseColor('rgb(10 20 30 / 25%)'), { r: 10, g: 20, b: 30, a: 0.25 });
    assert.deepEqual(parseColor('rgb(300, -5, 0)'), { r: 255, g: 0, b: 0, a: 1 });
    assert.deepEqual(parseColor(' Transparent '), { r: 0, g: 0, b: 0, a: 0 });
});

test('colors that are not hex or rgb are left to the browser', () => {
    for (const value of ['oklch(0.5 0.1 200)', 'color(srgb 1 0 0)', 'red', '#12345', 'rgb(1, 2)', 'rgb(a, b, c)', '']) {
        assert.equal(parseColor(value), null, value);
    }
});

test('a hex color rounds and limits its channels', () => {
    assert.equal(hexColor({ r: 255.4, g: -3, b: 127.5 }), '#FF0080');
});

test('an exported paint is a hex color with its alpha as the opacity', () => {
    const read = value => parseColor(value) ?? (value.startsWith('oklch(') ? { r: 31.4, g: 120, b: 255, a: 0.12 } : null);
    assert.deepEqual(exportPaint('rgb(154, 103, 0)', '', read), { value: '#9A6700', opacity: 1 });
    assert.deepEqual(exportPaint('oklch(0.58 0.16 255 / 0.12)', '', read), { value: '#1F78FF', opacity: 0.12 });
    assert.deepEqual(exportPaint('currentcolor', 'rgba(255, 0, 0, 0.5)', read), { value: '#FF0000', opacity: 0.5 });
    assert.deepEqual(exportPaint('rgba(0, 0, 0, 0)', '', read), { value: 'none', opacity: 1 });
});

test('paints that are not colors are exported as they are', () => {
    const read = () => {
        throw new Error('The paint was read as a color.');
    };
    for (const value of ['none', 'url(#hatch)', 'context-stroke', '']) {
        assert.deepEqual(exportPaint(value, '', read), { value, opacity: 1 });
    }

    assert.deepEqual(exportPaint('unknown(1)', '', () => null), { value: 'unknown(1)', opacity: 1 });
});

test('an exported opacity keeps three decimals', () => {
    assert.equal(exportOpacity(1), '1');
    assert.equal(exportOpacity(0.12 * 0.5), '0.06');
    assert.equal(exportOpacity(31 / 255), '0.122');
});

test('hatch stripes repeat across the box at the tile width', () => {
    const identity = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, identity, identity, { x: 0, width: 6 }, { x: 0, width: 3 }), 'M0,0L3,0L3,6L0,6ZM6,0L9,0L9,6L6,6Z');
});

test('hatch stripes follow the pattern transform and the element transform', () => {
    const toPattern = { a: 0, b: -1, c: 1, d: 0, e: 0, f: 0 };
    const fromPattern = { a: 0, b: 1, c: -1, d: 0, e: 10, f: 20 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 6, height: 12 }, toPattern, fromPattern, { x: 0, width: 6 }, { x: 0, width: 3 }), 'M16,20L16,23L10,23L10,20ZM16,26L16,29L10,29L10,26Z');
});

test('hatch stripes start from the tile offset and are cut at the box edges', () => {
    const identity = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, identity, identity, { x: -1, width: 6 }, { x: 0, width: 3 }), 'M0,0L2,0L2,6L0,6ZM5,0L8,0L8,6L5,6ZM11,0L12,0L12,6L11,6Z');
});

test('an empty stripe or a box that is not finite draws no hatch', () => {
    const identity = { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, identity, identity, { x: 0, width: 6 }, { x: 0, width: 0 }), '');
    assert.equal(hatchPath({ x: 0, y: 0, width: Infinity, height: 6 }, identity, identity, { x: 0, width: 6 }, { x: 0, width: 3 }), '');
    assert.equal(hatchPath({ x: 0, y: 0, width: 12, height: 6 }, { ...identity, a: NaN }, identity, { x: 0, width: 6 }, { x: 0, width: 3 }), '');
});

test('an inset clip is the box less its insets', () => {
    const box = { x: 10, y: 20, width: 40, height: 16 };
    assert.deepEqual(insetBox('inset(0px 50% 0px 0px)', box), { x: 10, y: 20, width: 20, height: 16 });
    assert.deepEqual(insetBox('inset(0px 25% 0px 50%)', box), { x: 30, y: 20, width: 10, height: 16 });
    assert.deepEqual(insetBox('inset(2px 10%)', box), { x: 14, y: 22, width: 32, height: 12 });
    assert.deepEqual(insetBox('inset(1px 2px 3px)', box), { x: 12, y: 21, width: 36, height: 12 });
    assert.deepEqual(insetBox('inset(4px)', box), { x: 14, y: 24, width: 32, height: 8 });
});

test('insets wider than the box leave an empty clip', () => {
    assert.deepEqual(insetBox('inset(0px 60% 0px 50%)', { x: 10, y: 20, width: 40, height: 16 }), { x: 30, y: 20, width: 0, height: 16 });
});

test('insets that are not plain lengths are left as they are', () => {
    for (const value of ['inset(0px calc(50% + 1px) 0px 0px)', 'inset(0px 50% round 2px)', 'inset(1px 2px 3px 4px 5px)', 'inset()', 'inset(1em)', 'inset(0px 50% 0px 0px) border-box', 'circle(50%)']) {
        assert.equal(insetBox(value, { x: 10, y: 20, width: 40, height: 16 }), null, value);
    }
});

test('working minutes, working days and snaps match the C# calendar in minutes', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [time, work, days, start, finish, point] of item.times) {
            assert.equal(calendar.work(time), work, `${item.name} work ${time}`);
            assert.ok(Math.abs(calendar.days(time) - days) < 1e-6, `${item.name} days ${time}`);
            assert.equal(calendar.snap(time, 'start'), start, `${item.name} start ${time}`);
            assert.equal(calendar.snap(time, 'finish'), finish, `${item.name} finish ${time}`);
            assert.equal(calendar.snap(time, 'point'), point, `${item.name} point ${time}`);
        }
    }
});

test('adding working days and working minutes matches the C# calendar', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [time, days, side, expected] of item.adds) {
            assert.equal(calendar.addDays(time, days, hours.sides[side]), expected, `${item.name} ${time} ${days} days ${hours.sides[side]}`);
        }

        for (const [time, minutes, side, expected] of item.works) {
            assert.equal(calendar.addWork(time, minutes, hours.sides[side]), expected, `${item.name} ${time} ${minutes} minutes ${hours.sides[side]}`);
        }
    }
});

test('moving in minutes keeps the working days like the C# code', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, to, expected] of item.moves) {
            assert.equal(moveTimeTo(calendar, { start, finish }, to).finish, expected, `${item.name} ${start}-${finish} to ${to}`);
        }
    }
});

test('a task shorter than a minute of a shorter day finishes at its start', () => {
    const weekday = [480, 720, 780, 1020];
    const calendar = createTimeCalendar({ weekTimes: [[], weekday, weekday, weekday, weekday, weekday, [540, 720]] });
    const monday = day(2026, 11, 2);
    const saturday = day(2026, 11, 7);
    assert.deepEqual(moveTimeTo(calendar, { start: at(monday, 8), finish: at(monday, 8, 1) }, at(saturday, 9)), { start: at(saturday, 9), finish: at(saturday, 9) });
});

test('the done edge in minutes matches the C# bars', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, progress, expected] of item.done) {
            assert.ok(Math.abs(timeDonePosition(calendar, { start, finish }, progress) - expected) < 1e-6, `${item.name} ${start}-${finish} ${progress}%`);
        }
    }
});

test('the done edge of a bar with times in the day precision matches the C# bars', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, progress, expected] of item.dayDone) {
            const task = { start: Math.floor(start / 1440), finish: (finish % 1440 === 0) ? (finish / 1440) - 1 : Math.floor(finish / 1440) };
            const position = dayDonePosition(calendar, task, [start, finish], progress);
            assert.ok(Math.abs(position - expected) < 1e-6, `${item.name} ${start}-${finish} ${progress}%`);
            if ((progress > 0) && (progress < 100)) {
                assert.equal(dayProgressAt(calendar, task, [start, finish], position), progress, `${item.name} ${start}-${finish} ${progress}% back`);
            }
        }
    }
});

test('a bar dropped on a row with another calendar keeps its working days like the commit', () => {
    for (const item of hours.recounts) {
        const before = createTimeCalendar(item.before);
        const after = createTimeCalendar(item.after);
        for (const [start, finish, movedStart, movedFinish] of item.rows) {
            assert.deepEqual(recountTimes(before, after, start, finish), [movedStart, movedFinish], `${item.name} ${start}-${finish}`);
        }
    }
});

test('the times of a dragged range in the day precision follow the commit', () => {
    const calendar = createTimeCalendar();
    const monday = day(2026, 11, 2);
    const task = { start: monday, finish: monday + 1, times: [at(monday, 8), at(monday + 1, 12)] };
    assert.deepEqual(dayRangeTimes(calendar, task, monday, monday + 1, 'move', false), [at(monday, 8), at(monday + 1, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday + 2, monday + 3, 'move', false), [at(monday + 2, 8), at(monday + 3, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday, monday + 2, 'finish', false), [at(monday, 8), at(monday + 2, 17)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday + 1, monday + 1, 'start', false), [at(monday + 1, 8), at(monday + 1, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, task, monday + 5, monday + 6, 'move', true), [at(monday + 5, 8), at(monday + 6, 12)]);
    assert.deepEqual(dayRangeTimes(calendar, null, monday, monday + 1), [at(monday, 8), at(monday + 1, 17)]);
});

test('a bar moved in the day precision keeps its time of day and the bars moved with it shift by working days like the commit', () => {
    for (const item of hours.calendars) {
        const calendar = createTimeCalendar(item.calendar);
        for (const [start, finish, days, movedStart, movedFinish] of item.dayMoves) {
            const task = { start: Math.floor(start / 1440), finish: (finish % 1440 === 0) && (finish > start) ? (finish / 1440) - 1 : Math.floor(finish / 1440), times: [start, finish] };
            assert.deepEqual(dayRangeTimes(calendar, task, task.start + days, task.finish + days, 'move', false), [movedStart, movedFinish], `${item.name} ${start}-${finish} ${days} days`);
        }

        for (const [start, finish, steps, movedStart, movedFinish] of item.dayShifts) {
            assert.deepEqual(shiftRangeTimes(calendar, [start, finish], steps), [movedStart, movedFinish], `${item.name} ${start}-${finish} ${steps} steps`);
        }
    }
});

test('date times and durations are written like the table cells', () => {
    for (const item of hours.texts) {
        for (const [time, end, expected] of item.clocks) {
            assert.equal(formatDateTime(time, end, item.texts), expected, `${item.culture} ${time} ${end}`);
        }

        for (const [value, unit, expected] of item.durations) {
            assert.equal(formatDuration(value, unit, item.texts), expected, `${item.culture} ${value} ${unit}`);
        }
    }
});

test('the snap unit follows the hour bands and the text size', () => {
    assert.equal(timeStep(2304, 12), 15);
    assert.equal(timeStep(2303, 12), 60);
    assert.equal(timeStep(576, 12), 60);
    assert.equal(timeStep(575, 12), 0);
    assert.equal(timeStep(2304, 24), 60);
});

test('zooming out of the hour bands hides the rows whose unit changes', () => {
    const limits = [2304, 576, 20, 6, 1.5];
    assert.deepEqual(hiddenRows(2400, 1000, limits, 2), { lower: true, upper: true });
    assert.deepEqual(hiddenRows(1000, 500, limits, 2), { lower: true, upper: true });
    assert.deepEqual(hiddenRows(100, 15, limits, 2), { lower: true, upper: false });
    assert.deepEqual(hiddenRows(500, 100, limits, 2), { lower: false, upper: false });
});

test('a bar moved in hours lands its start on working time and keeps its working days', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 8), finish: at(first, 17) };
    assert.deepEqual(moveTimes(calendar, task, at(first, 17, 30), false), { start: at(first + 1, 8), finish: at(first + 1, 17) });
    assert.deepEqual(moveTimes(calendar, task, at(first + 1, 7), false), { start: at(first + 1, 8), finish: at(first + 1, 17) });
    assert.deepEqual(moveTimes(calendar, task, at(first, 10), false), { start: at(first, 10), finish: at(first + 1, 10) });
    assert.deepEqual(moveTimes(calendar, task, at(first, 18), true), { start: at(first, 18), finish: at(first + 1, 3) });
    assert.deepEqual(moveTimes(calendar, { ...task, milestone: true }, at(first, 17), false), { start: at(first, 17), finish: at(first, 17) });
    assert.deepEqual(moveTimes(calendar, { ...task, group: true }, at(first + 4, 18), false), { start: at(first + 7, 8), finish: at(first + 7, 17) });
});

test('the other bars shift in hours by the working minutes of the grabbed bar', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 15), finish: at(first + 1, 10) };
    assert.deepEqual(shiftTimes(calendar, task, 120, 0, false), { start: at(first + 1, 8), finish: at(first + 1, 12) });
    assert.deepEqual(shiftTimes(calendar, task, 0, 0, false), task);
    assert.deepEqual(shiftTimes(calendar, task, 0, 90, true), { start: at(first, 16, 30), finish: at(first + 1, 11, 30) });
});

test('a day move in hours keeps the time of day and skips the days off', () => {
    const calendar = createTimeCalendar(null);
    assert.equal(shiftDays(calendar, at(first + 4, 10), 1, false, false), at(first + 7, 10));
    assert.equal(shiftDays(calendar, at(first + 7, 10), -1, false, false), at(first + 4, 10));
    assert.equal(shiftDays(calendar, at(first + 4, 10), 1, false, true), at(first + 5, 10));
    const nights = createTimeCalendar(hours.calendars.find(x => x.name === 'nights').calendar);
    assert.equal(shiftDays(nights, at(first + 5, 0), 1, true, false), at(first + 8, 0));
});

test('the ends in hours land on working time and stay one step apart', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 8), finish: at(first, 17) };
    assert.deepEqual(startTimes(calendar, task, at(first, 16, 30), false, 60), { start: at(first, 16), finish: task.finish });
    assert.deepEqual(startTimes(calendar, task, at(first, 12, 30), false, 60), { start: at(first, 13), finish: task.finish });
    assert.deepEqual(startTimes(calendar, task, at(first - 3, 10), false, 0), { start: at(first - 3, 10), finish: task.finish });
    assert.deepEqual(finishTimes(calendar, task, at(first, 9), false, 60), { start: task.start, finish: at(first, 9) });
    assert.deepEqual(finishTimes(calendar, task, at(first, 7), false, 60), { start: task.start, finish: at(first, 9) });
    assert.deepEqual(finishTimes(calendar, task, at(first, 9), false, 0), { start: task.start, finish: at(first, 17) });
    assert.deepEqual(finishTimes(calendar, task, at(first, 7), true, 60), { start: task.start, finish: at(first, 9) });
});

test('a task drawn in hours covers the cells under the pointer on working time', () => {
    const calendar = createTimeCalendar(null);
    assert.deepEqual(newTimes(calendar, at(first, 10), at(first, 8), 60, false), { start: at(first, 8), finish: at(first, 11) });
    assert.deepEqual(newTimes(calendar, at(first + 5, 10), at(first + 5, 12), 60, false), { start: at(first + 7, 8), finish: at(first + 7, 9) });
    assert.deepEqual(newTimes(calendar, at(first, 0), at(first + 1, 0), 0, false), { start: at(first, 8), finish: at(first + 1, 17) });
    assert.deepEqual(newTimes(calendar, at(first + 5, 10), at(first + 5, 12), 60, true), { start: at(first + 5, 10), finish: at(first + 5, 13) });
});

test('progress in hours counts the working time under the pointer', () => {
    const calendar = createTimeCalendar(null);
    const task = { start: at(first, 8), finish: at(first + 1, 17) };
    assert.equal(timeProgressAt(calendar, task, at(first, 17)), 50);
    assert.equal(timeProgressAt(calendar, task, at(first, 12, 30)), 25);
    assert.equal(timeProgressAt(calendar, task, at(first, 7)), 0);
    assert.equal(timeProgressAt(calendar, task, at(first + 2, 9)), 100);
    assert.equal(timeProgressAt(calendar, { start: at(first, 18), finish: at(first, 20) }, at(first, 19)), 50);
});

test('a dropped task starts and ends where the C# code puts it', () => {
    for (const item of hours.calendars) {
        const pair = { day: createCalendar(item.calendar), time: createTimeCalendar(item.calendar) };
        for (const [hourly, value, amount, unit, alt, start, finish, milestone] of item.drops) {
            assert.deepEqual(dropRange(pair, hourly === 1, value, amount, unit, alt === 1), { start, finish, milestone: milestone === 1 }, `${item.name} ${hourly} ${value} ${amount} ${unit} ${alt}`);
        }
    }
});

test('a drop without a usable duration takes one working day or one working hour', () => {
    assert.deepEqual(dropAmount(null, null, false, 0), { amount: 1, unit: 0 });
    assert.deepEqual(dropAmount(null, 2, true, 2), { amount: 1, unit: 1 });
    assert.deepEqual(dropAmount(-1, 0, false, 1), { amount: 1, unit: 0 });
    assert.deepEqual(dropAmount(Number.NaN, 0, true, 0), { amount: 1, unit: 1 });
    assert.deepEqual(dropAmount(3, null, false, 1), { amount: 3, unit: 1 });
    assert.deepEqual(dropAmount(0, 2, false, 0), { amount: 0, unit: 2 });
});

test('a day off starts and ends on the nominal working day', () => {
    assert.deepEqual(createTimeCalendar({ off: [0, 6], nominal: [540, 1080] }).nominal, [540, 1080]);
    assert.deepEqual(createTimeCalendar({ off: [0, 6] }).nominal, [480, 720, 780, 1020]);
    assert.deepEqual(createTimeCalendar({ off: [0, 1, 2, 3, 4, 5, 6] }).nominal, [0, 1440]);
    const pair = { day: createCalendar({ off: [0, 6] }), time: createTimeCalendar({ off: [0, 6], nominal: [540, 1080] }) };
    assert.deepEqual(dropRange(pair, false, first + 5, 1, 0, true), { start: at(first + 5, 9), finish: at(first + 5, 18), milestone: false });
    assert.deepEqual(dropRange(pair, false, first + 5, 1, 0, false), { start: at(first + 7, 8), finish: at(first + 7, 17), milestone: false });
});
