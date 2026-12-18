const ZoomSettle = 150;
const ScrollSettle = 150;
const WheelStep = 1.1;
const KeyZoomStep = 1.25;
const DragThreshold = 4;
const TouchSlop = 8;
const LongPress = 400;
const EdgeZone = 40;
const EdgeStep = 16;
const MaxFillRows = 1000;
const ReasonDuration = 3000;
const PreviewGap = 12;
const NoBreakSpace = String.fromCharCode(0xA0);
const ExportProperties = [
    ['fill', true, '#000000'],
    ['fill-opacity', true, '1'],
    ['fill-rule', true, 'nonzero'],
    ['stroke', true, 'none'],
    ['stroke-width', true, '1px'],
    ['stroke-dasharray', true, 'none'],
    ['stroke-dashoffset', true, '0px'],
    ['stroke-opacity', true, '1'],
    ['stroke-linecap', true, 'butt'],
    ['stroke-linejoin', true, 'miter'],
    ['shape-rendering', true, 'auto'],
    ['font-family', true, null],
    ['font-size', true, null],
    ['font-weight', true, '400'],
    ['font-style', true, 'normal'],
    ['letter-spacing', true, 'normal'],
    ['text-anchor', true, 'start'],
    ['visibility', true, 'visible'],
    ['color', true, null],
    ['opacity', false, '1'],
    ['clip-path', false, 'none']
];
const ExportDefinitions = 'defs, marker, symbol, clipPath, mask, pattern, linearGradient, radialGradient, filter';
const ExportGeometry = { rect: ['x', 'y', 'width', 'height', 'rx', 'ry'], circle: ['cx', 'cy', 'r'], ellipse: ['cx', 'cy', 'rx', 'ry'] };
const QueuedKeys = ['Enter', 'Tab', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Escape', 'Delete', 'Backspace', 'F2', 'Home', 'End', 'PageUp', 'PageDown'];
const AnswerLimit = 60000;
const AllRejections = 2147483647;
const EdgeWidth = 6;
const NarrowBar = 18;
const ConnectorGap = 10;
const BaseTextSize = 12;
const ConnectorRadius = 5;
const TouchConnectorRadius = 12;
const LinkHit = 5;
const TouchLinkHit = 12;
const BarRatio = 0.6;
const CoarseDayWidth = 6;
const UnixDay = 719162;
const DayMilliseconds = 86400000;
const SearchLimit = 3660;
const DayMinutes = 1440;
const MaxDay = 3652058;
const DefaultWorkTimes = [480, 720, 780, 1020];
const FullDayTimes = [0, 1440];
const HourBandLimits = [2304, 576, 20, 6, 1.5];
const Selected = 'mussel-gantt-selected';
const InputSelector = 'input, textarea, select, button, [contenteditable]:not([contenteditable="false" i])';
const SvgNamespace = 'http://www.w3.org/2000/svg';
const XmlNamespace = 'http://www.w3.org/XML/1998/namespace';
const Permission = { dates: 1, progress: 2, dependencies: 4, other: 8, constraints: 16, all: 31 };
const ElementKind = { bar: 0, row: 1, dependency: 2, background: 3 };
const LinkTypeNames = ['FS', 'SS', 'FF', 'SF'];
const ReturnDuration = 200;
const GhostNames = ['--mussel-gantt-task-color', '--mussel-gantt-font', '--mussel-font-family'];
const views = new Map();

export function band(width, limits) {
    for (let i = 0; i < limits.length; i++) {
        if (width >= limits[i]) {
            return i;
        }
    }

    return limits.length;
}

export function hiddenRows(baseWidth, width, limits, offset = 0) {
    const from = band(baseWidth, limits) - offset;
    const to = band(width, limits) - offset;
    return {
        lower: to > from,
        upper: (to > from) && (upperLevel(from) !== upperLevel(to))
    };
}

function upperLevel(level) {
    return level <= -2 ? 0 : level === -1 ? 1 : level <= 1 ? 2 : 3;
}

export function shiftRange(flowWidth, viewport) {
    return Math.max(0, flowWidth - viewport);
}

export function clampShift(value, max) {
    return Math.max(0, Math.min(max, value));
}

export function revealShift(shift, cellLeft, cellWidth, viewport) {
    if (cellLeft < shift) {
        return cellLeft;
    }

    if (cellLeft + cellWidth > shift + viewport) {
        return Math.max(0, Math.min(cellLeft, cellLeft + cellWidth - viewport));
    }

    return shift;
}

export function rowTops(text, rows) {
    if (!text) {
        return null;
    }

    const units = new Map();
    for (const part of text.split(',')) {
        const [index, size] = part.split(':').map(Number);
        units.set(index, size);
    }

    const tops = new Array(rows + 1).fill(0);
    for (let i = 0; i < rows; i++) {
        tops[i + 1] = tops[i] + (units.get(i) ?? 1);
    }

    return tops;
}

export function unitTop(tops, row) {
    if (!tops || (row <= 0)) {
        return row;
    }

    const rows = tops.length - 1;
    return row <= rows ? tops[row] : tops[rows] + row - rows;
}

export function rowAtUnit(tops, unit) {
    if (!tops || (unit < 0)) {
        return Math.floor(unit);
    }

    const rows = tops.length - 1;
    if (unit >= tops[rows]) {
        return rows + Math.floor(unit - tops[rows]);
    }

    let low = 0;
    let high = rows - 1;
    while (low < high) {
        const middle = (low + high + 1) >> 1;
        if (tops[middle] <= unit) {
            low = middle;
        } else {
            high = middle - 1;
        }
    }

    return low;
}

export function visibleRange(view) {
    const { top, height, left, width, rowHeight, dayWidth, rows, days, tops } = view;
    return {
        first: Math.max(0, rowAtUnit(tops, top / rowHeight)),
        last: Math.min(rows - 1, rowAtUnit(tops, Math.ceil((top + height) / rowHeight) - 1)),
        dayFirst: Math.max(0, Math.floor(left / dayWidth)),
        dayLast: Math.min(days - 1, Math.ceil((left + width) / dayWidth) - 1)
    };
}

export function covers(window, visible) {
    return (visible.first >= window.first) && (visible.last <= window.last) &&
        (visible.dayFirst >= window.dayFirst) && (visible.dayLast <= window.dayLast);
}

export function indicatorSide(left, right, viewLeft, viewRight) {
    if (viewRight <= viewLeft) {
        return null;
    }

    if (right <= viewLeft) {
        return 'left';
    }

    return left >= viewRight ? 'right' : null;
}

export function anchoredTop(top, from, to, rowHeight, height) {
    if (to < 0) {
        return 0;
    }

    const offset = from < 0 ? 0 : Math.min(Math.max(0, (from * rowHeight) - top), Math.max(0, height - rowHeight));
    return Math.max(0, (to * rowHeight) - offset);
}

export function windowFor(visible) {
    const rows = visible.last - visible.first + 1;
    const days = Math.max(1, visible.dayLast - visible.dayFirst + 1);
    return {
        first: Math.max(0, visible.first - rows),
        last: visible.last + rows,
        dayFirst: Math.max(0, visible.dayFirst - days),
        dayLast: visible.dayLast + days
    };
}

export function weekday(day) {
    return (((day + 1) % 7) + 7) % 7;
}

export function createCalendar(info) {
    const off = new Set(info?.off ?? [0, 6]);
    const days = new Map();
    const list = info?.days ?? [];
    for (let i = 0; i + 1 < list.length; i += 2) {
        days.set(list[i], list[i + 1]);
    }

    const working = [0, 1, 2, 3, 4, 5, 6].some(x => !off.has(x)) || [...days.values()].includes(2);
    const isWorking = day => {
        if (!working) {
            return true;
        }

        const kind = days.get(day);
        return kind === undefined ? !off.has(weekday(day)) : kind === 2;
    };
    const step = (day, direction, count) => {
        let current = day;
        let left = count;
        for (let i = 0; (left > 0) && (i < SearchLimit * Math.max(1, count)); i++) {
            current += direction;
            if (isWorking(current)) {
                left--;
            }
        }

        return current;
    };
    const calendar = {
        isWorking,
        next: day => (isWorking(day) ? day : step(day, 1, 1)),
        previous: day => (isWorking(day) ? day : step(day, -1, 1)),
        add: (day, count) => {
            if (count === 0) {
                return isWorking(day) ? day : step(day, 1, 1);
            }

            return count > 0 ? step(day, 1, count) : step(day, -1, -count);
        },
        count: (from, to) => {
            let count = 0;
            for (let day = from; day <= to; day++) {
                if (isWorking(day)) {
                    count++;
                }
            }

            return count;
        }
    };
    calendar.finishOf = (start, duration) => (isWorking(start) ? calendar.add(start, duration - 1) : calendar.add(start, duration));
    return calendar;
}

export function moveDates(calendar, task, delta, calendarDays) {
    if (delta === 0) {
        return { start: task.start, finish: task.finish };
    }

    let start = task.start + delta;
    if (calendarDays) {
        return { start, finish: task.milestone ? start : task.finish + delta };
    }

    if (!calendar.isWorking(start)) {
        start = delta > 0 ? calendar.next(start) : calendar.previous(start);
    }

    if (task.milestone) {
        return { start, finish: start };
    }

    if (task.group) {
        return { start, finish: task.finish + (start - task.start) };
    }

    return moveTo(calendar, task, start);
}

export function workingSteps(calendar, from, to) {
    if (to === from) {
        return 0;
    }

    return to > from ? calendar.count(from, to - 1) : -calendar.count(to, from - 1);
}

export function shiftDates(calendar, task, steps, days, calendarDays) {
    if (calendarDays) {
        return { start: task.start + days, finish: task.finish + days };
    }

    if (steps === 0) {
        return { start: task.start, finish: task.finish };
    }

    const start = calendar.add(task.start, steps);
    return task.group ? { start, finish: task.finish + (start - task.start) } : moveTo(calendar, task, start);
}

export function moveTo(calendar, task, start) {
    if (task.milestone) {
        return { start, finish: start };
    }

    const duration = calendar.count(task.start, task.finish);
    return { start, finish: duration > 0 ? calendar.finishOf(start, duration) : start + (task.finish - task.start) };
}

export function startDates(calendar, task, day, calendarDays) {
    const last = (calendarDays || calendar.isWorking(task.finish)) ? task.finish : calendar.previous(task.finish);
    return { start: Math.min(calendarDays ? day : calendar.next(day), last), finish: task.finish };
}

export function finishDates(calendar, task, day, calendarDays) {
    const first = (calendarDays || calendar.isWorking(task.start)) ? task.start : calendar.next(task.start);
    return { start: task.start, finish: Math.max(calendarDays ? day : calendar.previous(day), first) };
}

export function progressAt(calendar, task, position) {
    const duration = calendar.count(task.start, task.finish);
    if (duration <= 0) {
        const span = task.finish + 1 - task.start;
        return Math.max(0, Math.min(100, Math.round((position - task.start) * 100 / span)));
    }

    const day = Math.floor(position);
    if (day < task.start) {
        return 0;
    }

    if (day > task.finish) {
        return 100;
    }

    let worked = calendar.count(task.start, day - 1);
    if (calendar.isWorking(day)) {
        worked += position - day;
    }

    return Math.max(0, Math.min(100, Math.round(worked * 100 / duration)));
}

export function donePosition(calendar, task, progress) {
    const left = task.start;
    const right = task.finish + 1;
    if (progress <= 0) {
        return left;
    }

    if (progress >= 100) {
        return right;
    }

    const duration = calendar.count(task.start, task.finish);
    if (duration <= 0) {
        return left + ((right - left) * progress / 100);
    }

    const whole = Math.floor(duration * progress / 100);
    const fraction = ((duration * progress) % 100) / 100;
    const first = calendar.add(task.start, 0);
    const edge = fraction === 0 ? calendar.add(first, whole - 1) + 1 : calendar.add(first, whole) + fraction;
    return Math.max(left, Math.min(right, edge));
}

export function createTimeCalendar(info) {
    const off = new Set(info?.off ?? [0, 6]);
    const exceptions = new Map();
    const list = info?.dayTimes ?? [];
    for (let i = 0; i + 1 < list.length; i += 2 + list[i + 1]) {
        exceptions.set(list[i], list.slice(i + 2, i + 2 + list[i + 1]));
    }

    const given = Array.from({ length: 7 }, (_, i) => info?.weekTimes?.[i] ?? (off.has(i) ? [] : DefaultWorkTimes));
    const working = given.some(x => x.length > 0) || [...exceptions.values()].some(x => x.length > 0);
    const week = working ? given : given.map(() => FullDayTimes);
    const boundsOf = day => (working && exceptions.get(day)) || week[weekday(day)];
    const minutesOf = bounds => {
        let sum = 0;
        for (let i = 0; i + 1 < bounds.length; i += 2) {
            sum += bounds[i + 1] - bounds[i];
        }

        return sum;
    };
    const blockDays = [0];
    const blockMinutes = [0];
    for (let i = 0; i < 7; i++) {
        const minutes = minutesOf(week[weekday(i)]);
        blockDays.push(blockDays[i] + (minutes > 0 ? 1 : 0));
        blockMinutes.push(blockMinutes[i] + minutes);
    }

    const changed = working ? [...exceptions.keys()].sort((x, y) => x - y) : [];
    const dayChanges = [0];
    const minuteChanges = [0];
    for (const day of changed) {
        const rule = minutesOf(week[weekday(day)]);
        const minutes = minutesOf(exceptions.get(day));
        dayChanges.push(dayChanges[dayChanges.length - 1] + (minutes > 0 ? 1 : 0) - (rule > 0 ? 1 : 0));
        minuteChanges.push(minuteChanges[minuteChanges.length - 1] + minutes - rule);
    }

    const lowerBound = day => {
        let low = 0;
        let high = changed.length;
        while (low < high) {
            const middle = (low + high) >> 1;
            if (changed[middle] < day) {
                low = middle + 1;
            } else {
                high = middle;
            }
        }

        return low;
    };
    const daysBefore = day => (Math.floor(day / 7) * blockDays[7]) + blockDays[day % 7] + dayChanges[lowerBound(day)];
    const minutesBefore = day => (Math.floor(day / 7) * blockMinutes[7]) + blockMinutes[day % 7] + minuteChanges[lowerBound(day)];
    const worked = (bounds, offset) => {
        let sum = 0;
        for (let i = 0; i + 1 < bounds.length; i += 2) {
            if (offset <= bounds[i]) {
                break;
            }

            sum += Math.min(offset, bounds[i + 1]) - bounds[i];
        }

        return sum;
    };
    const placeIn = (bounds, value, finish) => {
        let sum = 0;
        for (let i = 0; i + 1 < bounds.length; i += 2) {
            const length = bounds[i + 1] - bounds[i];
            if (finish ? value <= sum + length : value < sum + length) {
                return bounds[i] + (value - sum);
            }

            sum += length;
        }

        return bounds.length > 0 ? bounds[bounds.length - 1] : 0;
    };
    const split = minutes => {
        const value = Math.max(0, Math.min((MaxDay + 1) * DayMinutes, minutes));
        const day = Math.min(MaxDay, Math.floor(value / DayMinutes));
        return { day, offset: value - (day * DayMinutes) };
    };
    const work = minutes => {
        const { day, offset } = split(minutes);
        return minutesBefore(day) + worked(boundsOf(day), offset);
    };
    const days = minutes => {
        const { day, offset } = split(minutes);
        const bounds = boundsOf(day);
        const length = minutesOf(bounds);
        return daysBefore(day) + (length > 0 ? worked(bounds, offset) / length : 0);
    };
    const limit = minutesBefore(MaxDay + 1);
    const at = (value, side) => {
        const target = Math.max(0, Math.min(limit, value));
        const finish = side === 'finish' ? target > 0 : target >= limit;
        let low = 0;
        let high = MaxDay;
        while (low < high) {
            const middle = low + Math.floor((high - low) / 2);
            const after = minutesBefore(middle + 1);
            if (finish ? after >= target : after > target) {
                high = middle;
            } else {
                low = middle + 1;
            }
        }

        return (low * DayMinutes) + placeIn(boundsOf(low), target - minutesBefore(low), finish);
    };
    const atDays = (position, side) => {
        const whole = Math.max(0, Math.min(daysBefore(MaxDay + 1) - 1, Math.floor(position)));
        let low = 0;
        let high = MaxDay;
        while (low < high) {
            const middle = low + Math.floor((high - low) / 2);
            if (daysBefore(middle + 1) > whole) {
                high = middle;
            } else {
                low = middle + 1;
            }
        }

        return at(minutesBefore(low) + Math.round(Math.max(0, position - whole) * minutesOf(boundsOf(low))), side);
    };
    const endsAtMidnight = day => {
        if (day < 0) {
            return false;
        }

        const bounds = boundsOf(day);
        return (bounds.length > 0) && (bounds[bounds.length - 1] === DayMinutes);
    };
    const onWorking = minutes => {
        const { day, offset } = split(minutes);
        const bounds = boundsOf(day);
        for (let i = 0; i + 1 < bounds.length; i += 2) {
            if ((offset >= bounds[i]) && (offset <= bounds[i + 1])) {
                return true;
            }
        }

        return (offset === 0) && endsAtMidnight(day - 1);
    };
    const resolve = (minutes, side) => {
        if (side !== 'point') {
            return side;
        }

        const { day, offset } = split(minutes);
        const bounds = boundsOf(day);
        for (let i = 0; i + 1 < bounds.length; i += 2) {
            if (offset === bounds[i]) {
                return 'start';
            }

            if (offset === bounds[i + 1]) {
                return 'finish';
            }
        }

        return (offset === 0) && endsAtMidnight(day - 1) ? 'finish' : 'start';
    };
    return {
        bounds: boundsOf,
        isWorking: day => minutesOf(boundsOf(day)) > 0,
        work,
        days,
        at,
        atDays,
        onWorking,
        snap: (minutes, side) => (side === 'point' ? (onWorking(minutes) ? minutes : at(work(minutes), 'start')) : at(work(minutes), side)),
        addDays: (minutes, count, side) => atDays(days(minutes) + count, resolve(minutes, side)),
        addWork: (minutes, count, side) => at(work(minutes) + count, resolve(minutes, side)),
        nominal: info?.nominal?.length > 0 ? info.nominal : (week.find(x => x.length > 0) ?? FullDayTimes)
    };
}

export function timeStep(dayWidth, textSize, limits) {
    const level = band(dayWidth * BaseTextSize / (textSize || BaseTextSize), limits ?? HourBandLimits) - 2;
    return level <= -2 ? 15 : level === -1 ? 60 : 0;
}

export function shiftDays(calendar, minutes, count, end, calendarDays) {
    const value = minutes + (count * DayMinutes);
    if ((count === 0) || calendarDays) {
        return value;
    }

    let day = Math.floor(value / DayMinutes) - (end && (value % DayMinutes === 0) ? 1 : 0);
    const offset = value - (day * DayMinutes);
    const direction = count > 0 ? 1 : -1;
    for (let i = 0; !calendar.isWorking(day) && (i < SearchLimit); i++) {
        day += direction;
    }

    return (day * DayMinutes) + offset;
}

export function moveTimes(calendar, task, target, calendarDays) {
    if (target === task.start) {
        return { start: task.start, finish: task.finish };
    }

    if (calendarDays) {
        return { start: target, finish: task.milestone ? target : task.finish + (target - task.start) };
    }

    const start = calendar.snap(target, task.milestone ? 'point' : 'start');
    return task.group ? { start, finish: task.finish + (start - task.start) } : moveTimeTo(calendar, task, start);
}

export function moveTimeTo(calendar, task, start) {
    if (task.milestone) {
        return { start, finish: start };
    }

    const duration = calendar.days(task.finish) - calendar.days(task.start);
    return { start, finish: duration > 0 ? Math.max(start, calendar.addDays(start, duration, 'finish')) : start + (task.finish - task.start) };
}

export function shiftTimes(calendar, task, steps, elapsed, calendarDays) {
    if (calendarDays) {
        return { start: task.start + elapsed, finish: task.finish + elapsed };
    }

    if (steps === 0) {
        return { start: task.start, finish: task.finish };
    }

    const start = calendar.addWork(task.start, steps, task.milestone ? 'point' : 'start');
    return task.group ? { start, finish: task.finish + (start - task.start) } : moveTimeTo(calendar, task, start);
}

export function startTimes(calendar, task, target, calendarDays, unit) {
    const start = calendarDays ? target : calendar.snap(target, 'start');
    const last = calendarDays
        ? task.finish - (unit || DayMinutes)
        : unit > 0 ? calendar.at(calendar.work(task.finish) - unit, 'start') : calendar.addDays(task.finish, -1, 'start');
    return { start: Math.min(start, Math.max(last, task.start)), finish: task.finish };
}

export function finishTimes(calendar, task, target, calendarDays, unit) {
    const finish = calendarDays ? target : calendar.snap(target, 'finish');
    const first = calendarDays
        ? task.start + (unit || DayMinutes)
        : unit > 0 ? calendar.at(calendar.work(task.start) + unit, 'finish') : calendar.addDays(task.start, 1, 'finish');
    return { start: task.start, finish: Math.max(finish, Math.min(first, task.finish)) };
}

export function newTimes(calendar, anchor, cell, unit, calendarDays) {
    const size = unit || DayMinutes;
    let start = Math.min(anchor, cell);
    let finish = Math.max(anchor, cell) + size;
    if (!calendarDays) {
        start = calendar.snap(start, 'start');
        finish = calendar.snap(finish, 'finish');
        if (finish <= start) {
            finish = unit > 0 ? calendar.at(calendar.work(start) + unit, 'finish') : calendar.addDays(start, 1, 'finish');
        }
    }

    return { start, finish };
}

export function timeProgressAt(calendar, task, position) {
    const duration = calendar.days(task.finish) - calendar.days(task.start);
    if (duration <= 0) {
        const span = task.finish - task.start;
        if (span <= 0) {
            return position >= task.start ? 100 : 0;
        }

        return Math.max(0, Math.min(100, Math.round((position - task.start) * 100 / span)));
    }

    const done = calendar.days(Math.max(task.start, Math.min(task.finish, position))) - calendar.days(task.start);
    return Math.max(0, Math.min(100, Math.round(done * 100 / duration)));
}

function calendarPair(info) {
    return { day: createCalendar(info), time: createTimeCalendar(info) };
}

function endDayOf(minutes) {
    const day = Math.floor(minutes / DayMinutes);
    return (minutes > 0) && (minutes === day * DayMinutes) ? day - 1 : day;
}

export function dropAmount(duration, unit, hourly, shownUnit) {
    return (duration !== null) && Number.isFinite(duration) && (duration >= 0)
        ? { amount: duration, unit: unit ?? shownUnit }
        : { amount: 1, unit: hourly ? 1 : 0 };
}

export function dropRange(pair, hourly, value, amount, unit, calendarDays) {
    const calendar = pair.time;
    const days = unit === 0;
    const minutes = days ? 0 : Math.round(unit === 1 ? amount * 60 : amount);
    const milestone = days ? amount === 0 : minutes === 0;
    let day = value;
    let start;
    if (hourly) {
        start = calendarDays ? value : calendar.snap(value, milestone ? 'point' : 'start');
    } else {
        day = calendarDays ? value : pair.day.add(value, 0);
        start = dayEdge(calendar, day, milestone);
    }

    if (milestone) {
        return { start, finish: start, milestone };
    }

    let finish;
    if (!days) {
        finish = calendarDays ? start + minutes : calendar.addWork(start, minutes, 'finish');
    } else if (!calendarDays) {
        finish = Math.max(start, calendar.addDays(start, amount, 'finish'));
    } else if (hourly) {
        finish = start + Math.round(amount * DayMinutes);
    } else {
        finish = dayEdge(calendar, day + Math.ceil(amount) - 1, true);
    }

    return { start, finish, milestone };
}

function dayEdge(calendar, day, end) {
    const bounds = calendar.bounds(day);
    const times = bounds.length > 0 ? bounds : calendar.nominal;
    return (day * DayMinutes) + (end ? times[times.length - 1] : times[0]);
}

export function dayDonePosition(calendar, task, times, progress) {
    const left = task.start;
    const right = task.finish + 1;
    if (progress <= 0) {
        return left;
    }

    if (progress >= 100) {
        return right;
    }

    const from = calendar.days(times[0]);
    const duration = calendar.days(times[1]) - from;
    if (duration <= 0) {
        return left + ((right - left) * progress / 100);
    }

    const done = from + (duration * progress / 100);
    const fraction = done - Math.floor(done);
    const time = calendar.atDays(done, 'finish');
    const edge = fraction < 1e-9 ? endDayOf(time) + 1 : Math.floor(time / DayMinutes) + fraction;
    return Math.max(left, Math.min(right, edge));
}

export function dayProgressAt(calendar, task, times, position) {
    const from = calendar.days(times[0]);
    const duration = calendar.days(times[1]) - from;
    if (duration <= 0) {
        const span = task.finish + 1 - task.start;
        return Math.max(0, Math.min(100, Math.round((position - task.start) * 100 / span)));
    }

    const day = Math.floor(position);
    const done = calendar.days(day * DayMinutes) + (calendar.isWorking(day) ? position - day : 0);
    return Math.max(0, Math.min(100, Math.round((done - from) * 100 / duration)));
}

export function dayRangeTimes(calendar, task, start, finish, zone, alt) {
    const dayStart = day => calendar.at(calendar.work(day * DayMinutes), 'start');
    const dayEnd = day => calendar.at(calendar.work((day + 1) * DayMinutes), 'finish');
    if (!task) {
        return [dayStart(start), dayEnd(finish)];
    }

    const [first, last] = task.times ?? [dayStart(task.start), dayEnd(task.finish)];
    if ((start === task.start) && (finish === task.finish)) {
        return [first, last];
    }

    if (zone === 'start') {
        return [dayStart(start), last];
    }

    if (zone === 'finish') {
        return [first, dayEnd(finish)];
    }

    const shift = (start - task.start) * DayMinutes;
    if (alt) {
        return [first + shift, last + shift];
    }

    const moved = moveTimeTo(calendar, { start: first, finish: last }, first + shift);
    return [moved.start, moved.finish];
}

export function shiftRangeTimes(calendar, times, steps) {
    if (steps === 0) {
        return times;
    }

    const moved = moveTimeTo(calendar, { start: times[0], finish: times[1] }, calendar.addDays(times[0], steps, 'start'));
    return [moved.start, moved.finish];
}

export function recountTimes(before, after, start, finish) {
    const duration = before.days(finish) - before.days(start);
    if (!(duration > 0)) {
        return [start, finish];
    }

    const first = after.snap(start, 'start');
    return [first, Math.max(first, after.addDays(first, duration, 'finish'))];
}

export function timeDonePosition(calendar, task, progress) {
    if (progress <= 0) {
        return task.start;
    }

    if (progress >= 100) {
        return task.finish;
    }

    const duration = calendar.days(task.finish) - calendar.days(task.start);
    if (duration <= 0) {
        return task.start + ((task.finish - task.start) * progress / 100);
    }

    return Math.max(task.start, Math.min(task.finish, calendar.atDays(calendar.days(task.start) + (duration * progress / 100), 'finish')));
}

export function dateParts(day) {
    const date = new Date((day - UnixDay) * DayMilliseconds);
    return { y: date.getUTCFullYear(), m: date.getUTCMonth() + 1, d: date.getUTCDate(), w: weekday(day) };
}

function pad(value, length) {
    return String(value).padStart(length, '0');
}

export function formatDate(day, texts) {
    return fill(texts.dateWithDay ?? '{0}', formatPattern(day, texts.datePattern ?? 'yyyy/MM/dd', texts), texts.dayNames?.[weekday(day)] ?? '');
}

export function formatDateTime(minutes, end, texts) {
    let day = Math.floor(minutes / DayMinutes);
    let offset = minutes - (day * DayMinutes);
    if (end && (offset === 0) && (day > 0)) {
        day--;
        offset = DayMinutes;
    }

    const clock = offset === DayMinutes ? '24:00' : `${Math.floor(offset / 60)}:${pad(offset % 60, 2)}`;
    return fill(texts.dateTime ?? '{0} {1}', formatDate(day, texts), clock);
}

export function formatDuration(value, unit, texts) {
    const rounded = Math.round(value * 100) / 100;
    const suffix = unit === 1 ? texts.workingHourUnit : unit === 2 ? texts.workingMinuteUnit : texts.workingDayUnit;
    return `${rounded === 0 ? 0 : rounded}${suffix ?? ''}`;
}

export function formatEditDate(day, texts) {
    return formatPattern(day, texts.editDatePattern ?? 'yyyy/MM/dd', texts);
}

function formatPattern(day, pattern, texts) {
    const parts = dateParts(day);
    return pattern.replace(/'[^']*'|"[^"]*"|\\.|\/|y+|M+|d+|g+/g, token => {
        switch (token[0]) {
            case "'":
            case '"':
                return token.slice(1, -1);
            case '\\':
                return token[1];
            case '/':
                return texts.dateSeparator ?? '/';
            case 'y':
                return token.length === 1 ? String(parts.y % 100) : token.length === 2 ? pad(parts.y % 100, 2) : pad(parts.y, token.length);
            case 'M':
                if (token.length >= 4) {
                    return texts.monthNames?.[parts.m - 1] ?? String(parts.m);
                }

                if (token.length === 3) {
                    return texts.abbreviatedMonthNames?.[parts.m - 1] ?? String(parts.m);
                }

                return token.length === 2 ? pad(parts.m, 2) : String(parts.m);
            case 'd':
                if (token.length >= 3) {
                    return texts.dayNames?.[parts.w] ?? '';
                }

                return token.length === 2 ? pad(parts.d, 2) : String(parts.d);
            default:
                return texts.eraName ?? '';
        }
    });
}

export function fill(format, ...values) {
    return format.replace(/\{\{|\}\}|\{(\d+)\}/g, (token, index) => {
        if (token === '{{') {
            return '{';
        }

        if (token === '}}') {
            return '}';
        }

        return String(values[Number(index)] ?? '');
    });
}

export function dayNumber(y, m, d) {
    const date = new Date(0);
    date.setUTCFullYear(y, m - 1, d);
    date.setUTCHours(0, 0, 0, 0);
    return UnixDay + Math.round(date.getTime() / DayMilliseconds);
}

export function monthGrid(y, m, weekStart) {
    const first = dayNumber(y, m, 1);
    const start = first - ((weekday(first) - weekStart + 7) % 7);
    return Array.from({ length: 42 }, (_, i) => start + i);
}

export function formatYearMonth(format, y, m, texts) {
    return fill(format ?? '{0}/{1}', y, m, texts?.abbreviatedMonthNames?.[m - 1] ?? String(m));
}

export function parseClipboard(text) {
    if (!text) {
        return [];
    }

    const source = text.replace(/(\r\n|\n|\r)$/, '');
    const rows = [];
    let row = [];
    let index = 0;
    for (;;) {
        const [cell, next] = readClipboardCell(source, index);
        row.push(cell);
        if (next >= source.length) {
            rows.push(row);
            return rows;
        }

        if (source[next] === '\t') {
            index = next + 1;
            continue;
        }

        rows.push(row);
        row = [];
        index = next + ((source[next] === '\r') && (source[next + 1] === '\n') ? 2 : 1);
    }
}

function readClipboardCell(text, index) {
    if (text[index] === '"') {
        const quoted = readQuotedCell(text, index);
        if (quoted) {
            return quoted;
        }
    }

    const rest = text.substring(index);
    const end = rest.search(/[\t\r\n]/);
    return end < 0 ? [rest, text.length] : [rest.substring(0, end), index + end];
}

function readQuotedCell(text, index) {
    let value = '';
    for (let i = index + 1; i < text.length; i++) {
        if (text[i] !== '"') {
            value += text[i];
            continue;
        }

        if (text[i + 1] === '"') {
            value += '"';
            i++;
            continue;
        }

        const next = i + 1;
        return (next >= text.length) || /[\t\r\n]/.test(text[next]) ? [value, next] : null;
    }

    return null;
}

export function toTsv(rows) {
    return rows.map(row => row.map(cell => (/[\t\r\n]/.test(cell) || cell.startsWith('"') ? `"${cell.replace(/"/g, '""')}"` : cell)).join('\t') + '\r\n').join('');
}

export function splitList(text, separators) {
    let parts = [text];
    for (const separator of separators ?? [',']) {
        parts = parts.flatMap(x => x.split(separator));
    }

    return parts.map(x => x.trim()).filter(x => x.length > 0);
}

export function assignedUnits(text, separators, names) {
    const known = new Set(names.map(x => x.toUpperCase()));
    const units = new Map();
    for (const item of splitList(text, separators)) {
        const match = known.has(item.toUpperCase()) ? null : /^(.+?)\s*([[［][^[\]［］]*[\]］])$/.exec(item);
        const key = (match ? match[1] : item).toUpperCase();
        if (!units.has(key)) {
            units.set(key, match ? match[2] : '');
        }
    }

    return units;
}

export function filterItems(items, text) {
    const key = foldText(text.trim());
    if (!key) {
        return items.slice();
    }

    const head = items.filter(x => foldText(x).startsWith(key));
    return head.concat(items.filter(x => !head.includes(x) && foldText(x).includes(key)));
}

export function currentItem(items, text) {
    const key = foldText(text.trim());
    return items.findIndex(x => foldText(x) === key);
}

function foldText(text) {
    return text.normalize('NFKC').toLowerCase();
}

export function nextIndex(count, index, step, accept) {
    for (let i = index + step; (i >= 0) && (i < count); i += step) {
        if (accept(i)) {
            return i;
        }
    }

    return -1;
}

export function keyName(e, mac) {
    const key = e.key;
    if (!key || ['Control', 'Shift', 'Alt', 'Meta', 'Unidentified', 'Process', 'Dead', 'AltGraph'].includes(key)) {
        return null;
    }

    const ctrl = mac ? e.metaKey : e.ctrlKey;
    if (mac ? e.ctrlKey : e.metaKey) {
        return null;
    }

    const code = e.code ?? '';
    let name;
    if (/^Key[A-Z]$/.test(code)) {
        name = code.slice(3);
    } else if (/^Digit[0-9]$/.test(code)) {
        name = code.slice(5);
    } else if ((code === 'NumpadAdd') || (key === '+') || ((ctrl || e.altKey) && ((code === 'Equal') || (key === '=')))) {
        name = 'Plus';
    } else if ((code === 'NumpadSubtract') || (key === '-') || ((ctrl || e.altKey) && ((code === 'Minus') || (key === '_')))) {
        name = 'Minus';
    } else if ((code === 'NumpadMultiply') || (key === '*')) {
        name = 'Multiply';
    } else if ((key === ' ') || (code === 'Space')) {
        name = 'Space';
    } else if (key === 'Esc') {
        name = 'Escape';
    } else if (key === 'Apps') {
        name = 'ContextMenu';
    } else {
        name = key.length === 1 ? key.toUpperCase() : key;
    }

    const parts = [];
    if (ctrl) {
        parts.push('Ctrl');
    }

    if (e.altKey) {
        parts.push('Alt');
    }

    if (e.shiftKey) {
        parts.push('Shift');
    }

    parts.push(name);
    return parts.join('+');
}

export function commandKey(name) {
    const lower = name.toLowerCase();
    return /(^|\+)(plus|minus|multiply)$/.test(lower) ? lower.replace('shift+', '') : lower;
}

export function pathPoints(d) {
    const points = [];
    let x = 0;
    let y = 0;
    for (const match of d.matchAll(/([MLHV])\s*(-?\d*\.?\d+(?:e[-+]?\d+)?)(?:[\s,]+(-?\d*\.?\d+(?:e[-+]?\d+)?))?/gi)) {
        const command = match[1].toUpperCase();
        if ((command === 'M') || (command === 'L')) {
            x = Number(match[2]);
            y = Number(match[3] ?? y);
        } else if (command === 'H') {
            x = Number(match[2]);
        } else {
            y = Number(match[2]);
        }

        points.push({ x, y });
    }

    return points;
}

export function polylineDistance(points, px, py) {
    let best = Infinity;
    for (let i = 1; i < points.length; i++) {
        const a = points[i - 1];
        const b = points[i];
        const dx = b.x - a.x;
        const dy = b.y - a.y;
        const length = (dx * dx) + (dy * dy);
        const t = length === 0 ? 0 : Math.max(0, Math.min(1, (((px - a.x) * dx) + ((py - a.y) * dy)) / length));
        best = Math.min(best, Math.hypot(px - (a.x + (t * dx)), py - (a.y + (t * dy))));
    }

    return best;
}

export function linkType(fromEnd, toEnd) {
    if (fromEnd === 'finish') {
        return toEnd === 'start' ? 0 : 2;
    }

    return toEnd === 'start' ? 1 : 3;
}

export function typeEnds(type) {
    return {
        from: (type === 0) || (type === 2) ? 'finish' : 'start',
        to: (type === 0) || (type === 1) ? 'start' : 'finish'
    };
}

export function connectReason(targets, id, type, successorIsGroup, permissions, texts) {
    const kind = targets?.targets?.[id];
    if (kind) {
        return fill(texts?.reasons?.[kind] ?? '{0}', targets.numbers?.[id] ?? '');
    }

    if (successorIsGroup && ((type === 2) || (type === 3))) {
        return texts?.reasons?.groupSuccessor ?? '';
    }

    if ((permissions & Permission.dependencies) === 0) {
        return texts?.reasons?.notAllowed ?? '';
    }

    return null;
}

export function nextMenuIndex(entries, index, step) {
    const count = entries.length;
    const start = index < 0 ? (step > 0 ? -1 : count) : index;
    for (let i = 1; i <= count; i++) {
        const next = (((start + (step * i)) % count) + count) % count;
        if (entries[next]?.name && entries[next].enabled) {
            return next;
        }
    }

    return -1;
}

export function reorderBoundary(offset, rowHeight, first, last) {
    return Math.max(first, Math.min(last, Math.round(offset / rowHeight)));
}

export function fillTarget(source, row, first, limit) {
    if ((row > source.bottom) && (limit > source.bottom)) {
        return { top: source.bottom + 1, bottom: Math.min(row, limit), down: true };
    }

    if ((row < source.top) && (first < source.top)) {
        return { top: Math.max(row, first), bottom: source.top - 1, down: false };
    }

    return null;
}

export function reorderLevel(level, expanded) {
    return Math.max(0, level - 1) + (expanded ? 1 : 0);
}

export function shadowKey(task) {
    return `${task.id}|${task.row}|${task.lane ?? 0}`;
}

export function runAt(runs, row) {
    let low = 0;
    let high = (runs?.length ?? 0) - 1;
    while (low <= high) {
        const middle = (low + high) >> 1;
        const item = runs[middle];
        if (row < item.from) {
            high = middle - 1;
        } else if (row > item.to) {
            low = middle + 1;
        } else {
            return item;
        }
    }

    return null;
}

export function edgeScroll(position, low, high) {
    if (position < low + EdgeZone) {
        return -Math.ceil(EdgeStep * Math.min(1, (low + EdgeZone - position) / EdgeZone));
    }

    if (position > high - EdgeZone) {
        return Math.ceil(EdgeStep * Math.min(1, (position - (high - EdgeZone)) / EdgeZone));
    }

    return 0;
}

export function aimAxis(aim, step, position, threshold) {
    if (!step) {
        aim.ready = step === 0;
        aim.from = null;
        return 0;
    }

    if (!aim.ready) {
        if (aim.from === null) {
            aim.from = position;
        }

        aim.ready = (step < 0 ? aim.from - position : position - aim.from) >= threshold;
    }

    return aim.ready ? step : 0;
}

function edgeAims() {
    return { x: { ready: false, from: null }, y: { ready: false, from: null } };
}

function aimEdges(aims, x, y, area, horizontal, vertical, threshold) {
    const dx = aimAxis(aims.x, horizontal ? edgeScroll(x, area.left, area.right) : null, x, threshold);
    const dy = aimAxis(aims.y, vertical ? edgeScroll(y, area.top, area.bottom) : null, y, threshold);
    return (dx === 0) && (dy === 0) ? null : { dx, dy };
}

function normalizeFamily(name) {
    return name.trim().replace(/^['"]|['"]$/g, '').toLowerCase();
}

function localUrl(value) {
    return value.replace(/url\(\s*(['"]?)[^#'")]*#([^'")]+)\1\s*\)/g, 'url(#$2)');
}

export function parseColor(text) {
    const value = String(text).trim().toLowerCase();
    if (value === 'transparent') {
        return { r: 0, g: 0, b: 0, a: 0 };
    }

    const hexMatch = /^#([0-9a-f]+)$/.exec(value);
    if (hexMatch) {
        let digits = hexMatch[1];
        if ((digits.length === 3) || (digits.length === 4)) {
            digits = [...digits].map(digit => digit + digit).join('');
        }

        if ((digits.length !== 6) && (digits.length !== 8)) {
            return null;
        }

        const channel = index => parseInt(digits.slice(index, index + 2), 16);
        return { r: channel(0), g: channel(2), b: channel(4), a: digits.length === 8 ? channel(6) / 255 : 1 };
    }

    const functionMatch = /^rgba?\(([^)]*)\)$/.exec(value);
    if (!functionMatch) {
        return null;
    }

    const parts = functionMatch[1].split(/[\s,/]+/).filter(part => part !== '');
    if ((parts.length < 3) || (parts.length > 4)) {
        return null;
    }

    const channel = part => part.endsWith('%') ? parseFloat(part) * 2.55 : parseFloat(part);
    const opacity = parts.length === 4 ? (parts[3].endsWith('%') ? parseFloat(parts[3]) / 100 : parseFloat(parts[3])) : 1;
    const color = { r: channel(parts[0]), g: channel(parts[1]), b: channel(parts[2]), a: opacity };
    if (![color.r, color.g, color.b, color.a].every(Number.isFinite)) {
        return null;
    }

    const limit = (number, high) => Math.min(high, Math.max(0, number));
    return { r: limit(color.r, 255), g: limit(color.g, 255), b: limit(color.b, 255), a: limit(color.a, 1) };
}

export function hexColor(color) {
    return `#${[color.r, color.g, color.b].map(channel => Math.round(Math.min(255, Math.max(0, channel))).toString(16).padStart(2, '0')).join('').toUpperCase()}`;
}

export function exportPaint(value, current, read) {
    if ((value === '') || (value === 'none') || value.startsWith('url(') || value.startsWith('context-')) {
        return { value, opacity: 1 };
    }

    const color = read(value.toLowerCase() === 'currentcolor' ? current : value);
    if (color === null) {
        return { value, opacity: 1 };
    }

    return color.a > 0 ? { value: hexColor(color), opacity: color.a } : { value: 'none', opacity: 1 };
}

export function exportOpacity(value) {
    return String(Math.round(value * 1000) / 1000);
}

function exportNumber(value) {
    return String(Math.round(value * 100) / 100);
}

function colorReader() {
    const colors = new Map();
    let context = null;
    const probe = value => {
        if (context === null) {
            const canvas = html('canvas');
            canvas.width = 1;
            canvas.height = 1;
            context = canvas.getContext('2d', { willReadFrequently: true });
        }

        context.clearRect(0, 0, 1, 1);
        context.fillStyle = value;
        context.fillRect(0, 0, 1, 1);
        const data = context.getImageData(0, 0, 1, 1).data;
        return { r: data[0], g: data[1], b: data[2], a: data[3] / 255 };
    };
    return value => {
        if (!colors.has(value)) {
            colors.set(value, parseColor(value) ?? (CSS.supports('color', value) ? probe(value) : null));
        }

        return colors.get(value);
    };
}

function exportValues(style, read) {
    const values = new Map();
    for (const [name] of ExportProperties) {
        values.set(name, localUrl(style.getPropertyValue(name)));
    }

    for (const kind of ['fill', 'stroke']) {
        const paint = exportPaint(values.get(kind), style.color, read);
        const opacity = parseFloat(values.get(`${kind}-opacity`));
        values.set(kind, paint.value);
        values.set(`${kind}-opacity`, exportOpacity(paint.opacity * (Number.isFinite(opacity) ? opacity : 1)));
    }

    const color = read(values.get('color'));
    if (color !== null) {
        values.set('color', hexColor(color));
    }

    return values;
}

function placeBaselines(root) {
    const shifts = new Map();
    const moves = [];
    for (const text of root.querySelectorAll('text, tspan')) {
        if ((text.localName === 'text') || text.hasAttribute('y')) {
            const shift = baselineShift(getComputedStyle(text), shifts);
            if (shift !== 0) {
                moves.push([text, shift]);
            }
        }
    }

    for (const [text, shift] of moves) {
        const list = text.y.baseVal;
        const values = list.numberOfItems === 0 ? [0] : Array.from({ length: list.numberOfItems }, (_, index) => list.getItem(index).value);
        text.setAttribute('y', values.map(value => exportNumber(value + shift)).join(' '));
    }

    for (const element of [root, ...root.querySelectorAll('[dominant-baseline]')]) {
        element.removeAttribute('dominant-baseline');
    }
}

function baselineShift(style, shifts) {
    const baseline = style.dominantBaseline;
    if (!baseline || (baseline === 'auto') || (baseline === 'alphabetic')) {
        return 0;
    }

    const key = `${style.fontStyle} ${style.fontWeight} ${style.fontStretch} ${style.fontSize} ${style.fontFamily}|${baseline}`;
    if (!shifts.has(key)) {
        const probe = svg('svg');
        probe.setAttribute('width', '0');
        probe.setAttribute('height', '0');
        probe.style.cssText = 'position:absolute;left:-100000px;top:0;visibility:hidden';
        const make = value => {
            const text = svg('text');
            text.style.fontFamily = style.fontFamily;
            text.style.fontSize = style.fontSize;
            text.style.fontWeight = style.fontWeight;
            text.style.fontStyle = style.fontStyle;
            text.style.fontStretch = style.fontStretch;
            text.style.dominantBaseline = value;
            text.textContent = 'Hg';
            probe.append(text);
            return text;
        };
        const shifted = make(baseline);
        const plain = make('alphabetic');
        document.body.append(probe);
        shifts.set(key, shifted.getBBox().y - plain.getBBox().y);
        probe.remove();
    }

    return shifts.get(key);
}

async function readDataUrl(url, base, cache) {
    const key = new URL(url, base).href;
    if (!cache.has(key)) {
        cache.set(key, (async () => {
            try {
                const response = await fetch(key, { mode: 'cors', credentials: 'same-origin' });
                if (!response.ok) {
                    return null;
                }

                const blob = await response.blob();
                return await new Promise(resolve => {
                    const reader = new FileReader();
                    reader.onload = () => resolve(reader.result);
                    reader.onerror = () => resolve(null);
                    reader.readAsDataURL(blob);
                });
            } catch {
                return null;
            }
        })());
    }

    return cache.get(key);
}

function inlineStyles(root, read) {
    const families = new Set();
    const entries = [];
    const walk = (element, parent) => {
        const style = getComputedStyle(element);
        const definition = element.closest(ExportDefinitions);
        if ((style.display === 'none') && !definition) {
            entries.push({ element, remove: true });
            return;
        }

        const values = exportValues(style, read);
        const attributes = [];
        for (const [name, inherited, initial] of ExportProperties) {
            const value = values.get(name);
            const base = inherited ? (parent?.get(name) ?? initial) : initial;
            if ((value !== base) || element.hasAttribute(name)) {
                attributes.push([name, value]);
            }
        }

        for (const name of ExportGeometry[element.localName] ?? []) {
            const value = style.getPropertyValue(name);
            if (value && (value !== 'auto')) {
                attributes.push([name, value.endsWith('px') ? value.slice(0, -2) : value]);
            }
        }

        if (element.localName === 'text') {
            for (const family of style.fontFamily.split(',')) {
                families.add(normalizeFamily(family));
            }
        }

        entries.push({ element, attributes });
        for (const child of element.children) {
            walk(child, values);
        }
    };
    walk(root, null);
    for (const entry of entries) {
        const element = entry.element;
        if (entry.remove) {
            element.remove();
            continue;
        }

        for (const attribute of [...element.attributes]) {
            const name = attribute.name;
            if ((name === 'class') || (name === 'style') || name.startsWith('data-') || name.startsWith('aria-')) {
                element.removeAttribute(name);
            }
        }

        for (const [name, value] of entry.attributes) {
            element.setAttribute(name, value);
        }
    }

    return families;
}

function inheritedValue(element, name, initial) {
    return element.closest(`[${name}]`)?.getAttribute(name) ?? initial;
}

function transformMatrix(list) {
    let matrix = new DOMMatrix();
    for (let i = 0; i < list.numberOfItems; i++) {
        matrix = matrix.multiply(list.getItem(i).matrix);
    }

    return matrix;
}

export function hatchPath(box, toPattern, fromPattern, tile, column) {
    const left = Math.max(column.x, 0);
    const right = Math.min(column.x + column.width, tile.width);
    const corners = [[box.x, box.y], [box.x + box.width, box.y], [box.x, box.y + box.height], [box.x + box.width, box.y + box.height]]
        .map(([x, y]) => [(toPattern.a * x) + (toPattern.c * y) + toPattern.e, (toPattern.b * x) + (toPattern.d * y) + toPattern.f]);
    const low = Math.min(...corners.map(corner => corner[0]));
    const high = Math.max(...corners.map(corner => corner[0]));
    const top = Math.min(...corners.map(corner => corner[1]));
    const bottom = Math.max(...corners.map(corner => corner[1]));
    if (!(right > left) || ![tile.x, tile.width, low, high, top, bottom].every(Number.isFinite)) {
        return '';
    }

    const point = (u, v) => `${exportNumber((fromPattern.a * u) + (fromPattern.c * v) + fromPattern.e)},${exportNumber((fromPattern.b * u) + (fromPattern.d * v) + fromPattern.f)}`;
    let path = '';
    for (let k = Math.floor((low - tile.x - right) / tile.width) + 1; tile.x + (k * tile.width) + left < high; k++) {
        const origin = tile.x + (k * tile.width);
        const from = Math.max(low, origin + left);
        const to = Math.min(high, origin + right);
        if (to > from) {
            path += `M${point(from, top)}L${point(to, top)}L${point(to, bottom)}L${point(from, bottom)}Z`;
        }
    }

    return path;
}

export function insetBox(value, box) {
    const match = /^inset\(([^()]*)\)$/.exec(value);
    const parts = match ? match[1].trim().split(/\s+/) : [];
    if ((parts.length === 0) || (parts.length > 4)) {
        return null;
    }

    const resolve = (part, size) => {
        const length = /^(-?\d*\.?\d+(?:e[+-]?\d+)?)(px|%)?$/i.exec(part);
        if (!length) {
            return NaN;
        }

        return length[2] === '%' ? Number(length[1]) * size / 100 : Number(length[1]);
    };
    const [top, right = top, bottom = top, left = right] = parts;
    const insets = [resolve(top, box.height), resolve(right, box.width), resolve(bottom, box.height), resolve(left, box.width)];
    if (!insets.every(Number.isFinite)) {
        return null;
    }

    return { x: box.x + insets[3], y: box.y + insets[0], width: Math.max(0, box.width - insets[1] - insets[3]), height: Math.max(0, box.height - insets[0] - insets[2]) };
}

function insetClips(root, nextId) {
    const clips = new Set();
    for (const element of root.querySelectorAll('[clip-path^="inset("]')) {
        if (!(element instanceof SVGGeometryElement) || element.parentElement.closest(ExportDefinitions) || (inheritedValue(element, 'stroke', 'none') !== 'none')) {
            continue;
        }

        const rect = insetBox(element.getAttribute('clip-path'), element.getBBox());
        if (rect === null) {
            continue;
        }

        const clip = svg('clipPath');
        clip.id = nextId();
        const shape = svg('rect');
        for (const [name, value] of Object.entries(rect)) {
            shape.setAttribute(name, exportNumber(value));
        }

        clip.append(shape);
        element.before(clip);
        element.setAttribute('clip-path', `url(#${clip.id})`);
        clips.add(`url(#${clip.id})`);
    }

    return clips;
}

function stripeColumns(pattern) {
    const user = SVGUnitTypes.SVG_UNIT_TYPE_USERSPACEONUSE;
    const tile = { x: pattern.x.baseVal.value, width: pattern.width.baseVal.value, height: pattern.height.baseVal.value };
    if ((pattern.patternUnits.baseVal !== user) || (pattern.patternContentUnits.baseVal !== user) || pattern.hasAttribute('viewBox') || pattern.href.baseVal || !(tile.height > 0)) {
        return null;
    }

    const columns = [];
    for (const rect of pattern.children) {
        if ((rect.localName !== 'rect') || rect.hasAttribute('transform') || rect.hasAttribute('clip-path') || (rect.rx.baseVal.value !== 0) || (rect.ry.baseVal.value !== 0)) {
            return null;
        }

        const fill = inheritedValue(rect, 'fill', '#000000');
        const y = rect.y.baseVal.value;
        if (!fill.startsWith('#') || (inheritedValue(rect, 'stroke', 'none') !== 'none') || (y > 0) || (y + rect.height.baseVal.value < tile.height)) {
            return null;
        }

        columns.push({ x: rect.x.baseVal.value, width: rect.width.baseVal.value, fill, opacity: parseFloat(inheritedValue(rect, 'fill-opacity', '1')) * parseFloat(rect.getAttribute('opacity') ?? '1') });
    }

    return columns.length > 0 ? { tile, columns } : null;
}

function flattenPatterns(root, nextId, insets) {
    const patterns = new Map();
    for (const pattern of root.querySelectorAll('pattern')) {
        const stripes = stripeColumns(pattern);
        if (stripes !== null) {
            patterns.set(`url(#${pattern.id})`, { pattern, ...stripes });
        }
    }

    for (const element of root.querySelectorAll('[fill^="url(#"]')) {
        const stripes = patterns.get(element.getAttribute('fill'));
        const geometry = ExportGeometry[element.localName];
        const clipped = element.getAttribute('clip-path');
        if (!stripes || !geometry || element.parentElement.closest(ExportDefinitions) || ((clipped !== null) && (!insets.has(clipped) || element.hasAttribute('transform')))) {
            continue;
        }

        const patternMatrix = transformMatrix(stripes.pattern.patternTransform.baseVal);
        const toPattern = patternMatrix.inverse();
        const fromPattern = transformMatrix(element.transform.baseVal).multiply(patternMatrix);
        const box = element.getBBox();
        const parent = element.parentElement;
        const opacity = parseFloat(inheritedValue(element, 'fill-opacity', '1'));
        const clip = svg('clipPath');
        clip.id = nextId();
        const paths = [];
        for (const column of stripes.columns) {
            const d = hatchPath(box, toPattern, fromPattern, stripes.tile, column);
            if (!d) {
                continue;
            }

            const path = svg('path');
            path.setAttribute('d', d);
            path.setAttribute('fill', column.fill);
            const value = exportOpacity(opacity * column.opacity);
            if (value !== inheritedValue(parent, 'fill-opacity', '1')) {
                path.setAttribute('fill-opacity', value);
            }

            if (inheritedValue(parent, 'stroke', 'none') !== 'none') {
                path.setAttribute('stroke', 'none');
            }

            for (const name of ['opacity', 'visibility']) {
                if (element.hasAttribute(name)) {
                    path.setAttribute(name, element.getAttribute(name));
                }
            }

            path.setAttribute('clip-path', `url(#${clip.id})`);
            paths.push(path);
        }

        if (paths.length > 0) {
            const shape = svg(element.localName);
            for (const name of [...geometry, 'transform']) {
                if (element.hasAttribute(name)) {
                    shape.setAttribute(name, element.getAttribute(name));
                }
            }

            clip.append(shape);
            if (clipped === null) {
                element.before(clip, ...paths);
            } else {
                const group = svg('g');
                group.setAttribute('clip-path', clipped);
                group.append(...paths);
                element.before(clip, group);
            }
        }

        if (inheritedValue(element, 'stroke', 'none') === 'none') {
            element.remove();
        } else {
            element.setAttribute('fill', 'none');
        }
    }

    const used = new Set([...root.querySelectorAll('[fill^="url(#"], [stroke^="url(#"]')].flatMap(element => [element.getAttribute('fill'), element.getAttribute('stroke')]));
    for (const [paint, stripes] of patterns) {
        if (!used.has(paint)) {
            stripes.pattern.remove();
        }
    }
}

async function fontFaceRules() {
    const result = [];
    const visit = (rules, base) => {
        for (const rule of rules) {
            if (rule instanceof CSSFontFaceRule) {
                result.push({ rule, base });
            } else if (rule instanceof CSSImportRule) {
                try {
                    if (rule.styleSheet) {
                        visit(rule.styleSheet.cssRules, rule.styleSheet.href ?? base);
                    }
                } catch {
                }
            } else if (rule.cssRules) {
                visit(rule.cssRules, base);
            }
        }
    };
    for (const sheet of document.styleSheets) {
        const base = sheet.href ?? document.baseURI;
        let rules = null;
        try {
            rules = sheet.cssRules;
        } catch {
            rules = null;
        }

        if (rules) {
            visit(rules, base);
            continue;
        }

        if (!sheet.href) {
            continue;
        }

        try {
            const response = await fetch(sheet.href, { mode: 'cors' });
            if (response.ok) {
                const parsed = new CSSStyleSheet();
                parsed.replaceSync((await response.text()).replace(/@import[^;]*;/g, ''));
                visit(parsed.cssRules, sheet.href);
            }
        } catch {
        }
    }

    return result;
}

async function embedFonts(families, cache) {
    if (families.size === 0) {
        return '';
    }

    const ranges = value => (value || 'U+0-10FFFF').replace(/\s+/g, '').toLowerCase();
    const loaded = new Set();
    for (const face of document.fonts ?? []) {
        if (face.status === 'loaded') {
            loaded.add(`${normalizeFamily(face.family)}|${ranges(face.unicodeRange)}`);
        }
    }

    const faces = [];
    for (const { rule, base } of await fontFaceRules()) {
        const family = rule.style.getPropertyValue('font-family');
        const range = rule.style.getPropertyValue('unicode-range');
        if (!families.has(normalizeFamily(family)) || !loaded.has(`${normalizeFamily(family)}|${ranges(range)}`)) {
            continue;
        }

        const sources = [...rule.style.getPropertyValue('src').matchAll(/url\(\s*(['"]?)(.*?)\1\s*\)\s*(?:format\(\s*(['"]?)(.*?)\3\s*\))?/g)]
            .map(match => ({ url: match[2], format: match[4] ?? '' }));
        const source = sources.find(x => x.format === 'woff2') ?? sources[0];
        const data = source ? await readDataUrl(source.url, base, cache) : null;
        if (!data) {
            continue;
        }

        const descriptors = ['font-weight', 'font-style', 'font-stretch', 'unicode-range']
            .map(name => [name, rule.style.getPropertyValue(name)])
            .filter(([, value]) => value)
            .map(([name, value]) => `${name}:${value};`)
            .join('');
        faces.push(`@font-face{font-family:${family};src:url(${data})${source.format ? ` format("${source.format}")` : ''};${descriptors}}`);
    }

    return faces.join('');
}

export function canDrawAt(context, x, y) {
    try {
        context.fillStyle = '#010203';
        context.fillRect(x, y, 1, 1);
        const probe = context.getImageData(x, y, 1, 1).data;
        context.clearRect(x, y, 1, 1);
        return (probe[0] === 1) && (probe[1] === 2) && (probe[2] === 3);
    } catch {
        return false;
    }
}

async function rasterize(text, width, height, options) {
    const scale = options.scale > 0 ? options.scale : 1;
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(width * scale));
    canvas.height = Math.max(1, Math.round(height * scale));
    const context = canvas.getContext('2d');
    if (!context || (canvas.width !== Math.max(1, Math.round(width * scale))) || (canvas.height !== Math.max(1, Math.round(height * scale)))) {
        return { tooLarge: true };
    }

    if (!canDrawAt(context, canvas.width - 1, canvas.height - 1)) {
        return { tooLarge: true };
    }

    const url = URL.createObjectURL(new Blob([text], { type: 'image/svg+xml' }));
    try {
        const image = new Image();
        image.src = url;
        await image.decode();
        context.drawImage(image, 0, 0, canvas.width, canvas.height);
    } finally {
        URL.revokeObjectURL(url);
    }

    const blob = await new Promise(resolve => canvas.toBlob(resolve, `image/${options.format}`, options.quality));
    return blob ? { blob } : { tooLarge: true };
}

export function attach(root, dotnet, options, initial) {
    const view = new GanttView(root, dotnet, options, initial);
    return {
        dispose: () => view.dispose(),
        scrollTo: (x, top) => view.scrollTo(x, top),
        setState: state => view.setState(state),
        setCalendar: calendar => view.setCalendar(calendar),
        setTaskCalendars: calendars => view.setTaskCalendars(calendars),
        setTexts: texts => view.setTexts(texts),
        setCommands: commands => view.setCommands(commands),
        setMovable: value => view.setMovable(value),
        setResources: names => view.setResources(names),
        setCalendarNames: names => view.setCalendarNames(names),
        select: (tasks, links, active, column, rows, row) => view.selectFromHost(tasks, links, active, column, rows, row),
        showReason: text => view.showReason(text),
        showPreview: lines => view.showPreview(lines),
        hidePreview: () => view.hidePreview(),
        writeClipboard: text => view.writeClipboard(text),
        openDependency: info => view.openDependency(info),
        zoomCommand: name => view.zoomCommand(name),
        reveal: (day, row, end) => view.reveal(day, row, end),
        visibleDays: () => view.visibleDays(),
        exportGantt: exportOptions => view.exportGantt(exportOptions),
        takeExport: id => view.takeExport(id)
    };
}

export function attachSource(element) {
    const source = new DragSource(element);
    return {
        dispose: () => source.dispose()
    };
}

function wheelDelta(e, size) {
    if (e.deltaMode === 1) {
        return 16;
    }

    return e.deltaMode === 2 ? size : 1;
}

function svg(name, className) {
    const element = document.createElementNS(SvgNamespace, name);
    if (className) {
        element.setAttribute('class', className);
    }

    return element;
}

function html(name, className, text) {
    const element = document.createElement(name);
    if (className) {
        element.className = className;
    }

    if (text !== undefined) {
        element.textContent = text;
    }

    return element;
}

function linkKey(predecessor, successor) {
    return `${predecessor}\n${successor}`;
}

function splitKey(key) {
    const index = key.indexOf('\n');
    return [key.slice(0, index), key.slice(index + 1)];
}

function sameText(a, b) {
    const normalize = text => (text ?? '').replace(/\r\n?/g, '\n').replace(/\n$/, '');
    return normalize(a) === normalize(b);
}

function emptySelection() {
    return { tasks: new Set(), excluded: new Set(), from: -1, to: -1, active: null, anchor: null, links: new Set(), rows: false, cols: null, focusCell: null };
}

class GanttView {
    constructor(root, dotnet, options, initial) {
        this.root = root;
        this.dotnet = dotnet;
        this.options = options;
        this.scroller = root.querySelector('.mussel-gantt-scroller');
        this.shift = 0;
        this.maxShift = 0;
        this.requested = null;
        this.frame = 0;
        this.scrollTimer = 0;
        this.zoom = null;
        this.live = null;
        this.disposed = false;
        this.listeners = [];
        this.origin = Number(root.dataset.origin);
        this.calendar = createCalendar(initial.calendar);
        this.timeCalendar = createTimeCalendar(initial.calendar);
        this.setTaskCalendars(initial.taskCalendars);
        this.texts = initial.texts;
        this.state = initial.state;
        this.setCommands(initial.commands);
        this.selection = emptySelection();
        this.marked = [];
        this.pending = [];
        this.commits = Promise.resolve();
        this.chain = Promise.resolve();
        this.inFlight = new Set();
        this.rejections = 0;
        this.waiting = false;
        this.preview = null;
        this.previewWaits = new Set();
        this.sending = null;
        this.press = null;
        this.drag = null;
        this.linking = null;
        this.movable = false;
        this.hovered = null;
        this.hoverFrame = 0;
        this.pointer = null;
        this.edgeFrame = 0;
        this.reason = null;
        this.menu = null;
        this.dialog = null;
        this.copiedText = null;
        this.touches = new Map();
        this.pinch = null;
        this.pointerType = 'mouse';
        this.editState = 'ready';
        this.editCell = null;
        this.tabStart = null;
        this.keyQueue = [];
        this.compositionEndAt = 0;
        this.resources = initial.resources;
        this.calendarNames = initial.calendarNames;
        this.calendarInfo = initial.calendar;
        this.popup = null;
        this.drop = null;
        this.external = null;
        this.exports = new Map();
        this.exportCount = 0;
        this.textSize = BaseTextSize;
        this.barHeight = BarRatio;
        this.top = 0;
        this.anchor = root.dataset.anchor;
        this.mac =/Mac|iPhone|iPad/.test(navigator.platform ?? '');
        this.observer = new MutationObserver(() => this.rendered());
        this.observer.observe(root, { attributes: true, attributeFilter: ['data-render'] });
        this.resizer = new ResizeObserver(() => {
            this.measureText();
            this.layout();
            this.request();
            this.placeIndicators();
        });
        this.resizer.observe(this.scroller);
        this.listen(this.scroller, 'scroll', () => this.scrolled(), { passive: true });
        this.listen(this.scroller, 'wheel', e => this.wheel(e), { passive: false });
        this.listen(root, 'pointerdown', e => this.down(e));
        this.listen(root, 'pointermove', e => this.hover(e));
        this.listen(root, 'pointerleave', () => this.setHovered(null));
        this.listen(root, 'click', e => this.click(e));
        this.listen(root, 'dblclick', e => this.doubleClick(e));
        this.listen(root, 'contextmenu', e => this.contextMenu(e));
        this.listen(root, 'keydown', e => this.keyDown(e));
        this.listen(root, 'focusout', e => this.focusOut(e));
        this.listen(root, 'pointerover', e => this.cellTitle(e));
        this.listen(root, 'scroll', e => this.barScrolled(e), { capture: true, passive: true });
        this.listen(document, 'paste', e => this.paste(e));
        this.listen(document, 'pointerdown', e => this.outsideDown(e), { capture: true });
        this.listen(window, 'blur', () => {
            this.cancelDrag();
            this.closeMenu();
        });
        this.listen(window, 'resize', () => this.placeSink());
        this.listen(window, 'scroll', () => this.followScroll(), { capture: true, passive: true });
        this.sink = this.createSink();
        this.notice = html('div', 'mussel-gantt-notice');
        this.notice.setAttribute('role', 'status');
        this.notice.setAttribute('aria-live', 'polite');
        this.float().append(this.notice);
        this.ensureLayers();
        this.layout();
        this.measureText();
        this.scroller.scrollLeft = options.scrollX;
        this.scroller.scrollTop = options.scrollTop;
        this.request();
        views.set(root, this);
        root.setAttribute('data-attached', '');
    }

    listen(target, type, handler, options) {
        target.addEventListener(type, handler, options);
        this.listeners.push(() => target.removeEventListener(type, handler, options));
    }

    dispose() {
        this.disposed = true;
        if (views.get(this.root) === this) {
            views.delete(this.root);
        }

        this.loseExternal();
        for (const remove of this.listeners) {
            remove();
        }

        this.listeners = [];
        this.observer.disconnect();
        this.resizer.disconnect();
        cancelAnimationFrame(this.frame);
        cancelAnimationFrame(this.hoverFrame);
        cancelAnimationFrame(this.edgeFrame);
        clearTimeout(this.scrollTimer);
        clearTimeout(this.press?.timer);
        if (this.zoom) {
            clearTimeout(this.zoom.timer);
        }

        this.hideReason();
        this.closeMenu();
        this.closeDialog();
        this.closePopup();
        this.sink?.remove();
        this.notice?.remove();
        this.drop?.remove();
        this.live?.cleanup?.();
    }

    call(method, ...args) {
        if (this.disposed) {
            return Promise.resolve();
        }

        return this.dotnet.invokeMethodAsync(method, ...args).catch(() => { });
    }

    answered(promise) {
        let timer = 0;
        let arm = null;
        const limit = new Promise((_, reject) => {
            const expire = () => {
                if (this.preview) {
                    this.previewWaits.add(arm);
                    return;
                }

                reject(new Error('No answer'));
            };
            arm = () => {
                timer = setTimeout(expire, AnswerLimit);
            };
            arm();
        });
        return Promise.race([promise, limit]).finally(() => {
            clearTimeout(timer);
            this.previewWaits.delete(arm);
        });
    }

    track(promise) {
        this.inFlight.add(promise);
        promise.finally(() => this.inFlight.delete(promise)).catch(() => { });
        return promise;
    }

    async idle() {
        while (this.inFlight.size > 0) {
            await Promise.allSettled([...this.inFlight]);
        }
    }

    part(name) {
        return this.root.querySelector(`.mussel-gantt-${name}`);
    }

    data() {
        const d = this.root.dataset;
        const rows = Number(d.rows);
        return {
            origin: Number(d.origin),
            days: Number(d.days),
            dayWidth: Number(d.dayWidth),
            rowHeight: Number(d.rowHeight),
            rows,
            tops: this.tallTops(d.tall, rows),
            version: Number(d.version),
            rowStamp: Number(d.rowStamp),
            window: { first: Number(d.first), last: Number(d.last), dayFirst: Number(d.firstDay), dayLast: Number(d.lastDay) }
        };
    }

    tallTops(text, rows) {
        if ((text !== this.tall?.text) || (rows !== this.tall?.rows)) {
            this.tall = { text, rows, tops: rowTops(text, rows) };
        }

        return this.tall.tops;
    }

    rowTop(row, d = this.data()) {
        return unitTop(d.tops, row) * d.rowHeight;
    }

    rowBottom(row, d = this.data()) {
        return unitTop(d.tops, row + 1) * d.rowHeight;
    }

    setState(state) {
        this.state = state;
        if (state.readOnly) {
            this.cancelDrag();
            this.cancelLinking();
        }

        this.drawOverlay();
        this.placeSink();
        this.refreshExternal();
    }

    setCalendar(info) {
        this.calendar = createCalendar(info);
        this.timeCalendar = createTimeCalendar(info);
        this.calendarInfo = info;
    }

    setTaskCalendars(calendars) {
        this.taskCalendars = new Map(Object.entries(calendars).map(([key, info]) => [key, calendarPair(info)]));
    }

    dayCalendarOf(task) {
        return task.calendars?.day ?? this.taskCalendars.get(task.calendar)?.day ?? this.calendar;
    }

    timeCalendarOf(task) {
        return task.calendars?.time ?? this.taskCalendars.get(task.calendar)?.time ?? this.timeCalendar;
    }

    setTexts(texts) {
        this.texts = texts;
        this.sink?.setAttribute('aria-label', texts.cellInputLabel ?? '');
    }

    announce(text) {
        if (text) {
            this.notice.textContent = this.notice.textContent === text ? text + NoBreakSpace : text;
        }
    }

    setCommands(commands) {
        this.commandList = commands;
        this.commandMap = new Map();
        for (const command of commands) {
            for (const key of command.keys) {
                this.commandMap.set(commandKey(key), command);
            }
        }
    }

    command(name) {
        return this.commandList.find(x => x.name === name);
    }

    setMovable(value) {
        this.movable = Boolean(value);
        this.root.classList.toggle('mussel-gantt-movable', this.movable);
    }

    tableWidth() {
        const table = this.part('table');
        return table && this.part('body') ? table.offsetWidth : 0;
    }

    measureText() {
        const style = getComputedStyle(this.root);
        const size = parseFloat(style.fontSize) || BaseTextSize;
        if (size !== this.textSize) {
            this.textSize = size;
            this.call('SetTextSize', size);
        }

        const height = parseFloat(style.getPropertyValue('--mussel-gantt-bar-height')) || BarRatio;
        if (height !== this.barHeight) {
            this.barHeight = height;
            this.call('SetBarHeight', height);
        }
    }

    visible() {
        const d = this.data();
        return visibleRange({
            top: this.scroller.scrollTop,
            height: Math.max(0, this.scroller.clientHeight - (d.rowHeight * 2)),
            left: this.scroller.scrollLeft,
            width: Math.max(0, this.scroller.clientWidth - this.tableWidth()),
            rowHeight: d.rowHeight,
            dayWidth: d.dayWidth,
            rows: d.rows,
            days: d.days,
            tops: d.tops
        });
    }

    request() {
        if (this.disposed || this.zoom) {
            return;
        }

        const d = this.data();
        const visible = this.visible();
        if (covers(this.requested ?? d.window, visible)) {
            return;
        }

        const next = windowFor(visible);
        this.requested = next;
        this.call('SetWindow', d.origin, next.first, next.last, next.dayFirst, next.dayLast);
    }

    scrolled() {
        this.top = this.scroller.scrollTop;
        if (!this.frame) {
            this.frame = requestAnimationFrame(() => {
                this.frame = 0;
                this.request();
                this.placeSink();
                this.placeReorders();
                this.updateExternal();
                this.placeIndicators();
                if (this.drag?.kind === 'fill') {
                    this.placeFillFrame(this.drag);
                }
            });
        }

        clearTimeout(this.scrollTimer);
        this.scrollTimer = setTimeout(() => {
            const d = this.data();
            this.call('ScrolledAsync', d.origin, this.scroller.scrollLeft / d.dayWidth, this.scroller.scrollTop);
        }, ScrollSettle);
    }

    scrollTo(x, top) {
        this.scroller.scrollLeft = x;
        this.scroller.scrollTop = top;
        this.request();
    }

    reveal(x, row, end) {
        const d = this.data();
        const width = Math.max(0, this.scroller.clientWidth - this.tableWidth());
        const margin = this.state.hourly ? d.dayWidth / 12 : 2 * d.dayWidth;
        this.scroller.scrollLeft = end ? x - width + margin : x - margin;
        if (row >= 0) {
            const height = Math.max(0, this.scroller.clientHeight - (d.rowHeight * 2));
            const top = this.rowTop(row, d);
            const bottom = this.rowBottom(row, d);
            if (top < this.scroller.scrollTop) {
                this.scroller.scrollTop = top;
            } else if (bottom > this.scroller.scrollTop + height) {
                this.scroller.scrollTop = Math.min(top, bottom - height);
            }
        }

        this.request();
    }

    placeIndicators() {
        const layer = this.part('indicators');
        if (!layer) {
            return;
        }

        const width = this.scroller.clientWidth;
        const text = `${width}px`;
        if (layer.style.getPropertyValue('--mussel-gantt-scroller-width') !== text) {
            layer.style.setProperty('--mussel-gantt-scroller-width', text);
        }

        const left = this.scroller.scrollLeft;
        const right = left + Math.max(0, width - this.tableWidth());
        for (const item of layer.querySelectorAll('.mussel-gantt-indicator')) {
            const side = indicatorSide(Number(item.dataset.left), Number(item.dataset.right), left, right);
            if (side === (item.dataset.side ?? null)) {
                continue;
            }

            if (side) {
                item.dataset.side = side;
            } else {
                delete item.dataset.side;
            }
        }
    }

    indicatorHit(element) {
        return { kind: 'indicator', row: Number(element.dataset.row), left: Number(element.dataset.left) };
    }

    rendered() {
        if (this.disposed) {
            return;
        }

        this.measureText();
        const d = this.data();
        this.requested = null;
        const zoom = this.zoom;
        if (zoom?.sent && (Math.abs(d.dayWidth - zoom.width) < 0.01)) {
            this.endZoom();
            const anchor = zoom.anchor + (zoom.origin - d.origin);
            this.scroller.scrollLeft = (anchor * d.dayWidth) - zoom.offset;
        } else if (d.origin !== this.origin) {
            this.scroller.scrollLeft += (this.origin - d.origin) * d.dayWidth;
        }

        this.origin = d.origin;
        const anchor = this.root.dataset.anchor;
        if (anchor && (anchor !== this.anchor)) {
            this.anchor = anchor;
            const [, from, to] = anchor.split(' ').map(Number);
            this.scroller.scrollTop = anchoredTop(this.top, from, to, d.rowHeight, Math.max(d.rowHeight, this.scroller.clientHeight - (d.rowHeight * 2)));
        }

        this.settleLive();
        if (this.root.dataset.layout !== this.layoutStamp) {
            this.layout();
        }

        this.ensureLayers();
        this.settlePending();
        if (this.drag?.kind === 'bar') {
            this.shadowMoved(this.drag);
        }

        this.placeReorders();
        this.refreshExternal();
        this.placeIndicators();
        this.refreshActive();
        this.applySelection();
        this.setMovable(this.movable);
        this.drawOverlay();
        this.placeSink();
        this.request();
        if (this.drag?.kind === 'fill') {
            this.placeFillFrame(this.drag);
        }
    }

    layout() {
        this.layoutStamp = this.root.dataset.layout;
        const bar = this.part('tablebar');
        const corner = this.part('corner');
        const clip = corner?.querySelector('.mussel-gantt-flowclip');
        const flow = corner?.querySelector('.mussel-gantt-flow');
        if (!bar || !clip || !flow) {
            this.maxShift = 0;
            this.applyShift(0);
            return;
        }

        this.maxShift = shiftRange(flow.offsetWidth, clip.clientWidth);
        bar.style.setProperty('--mussel-gantt-scrollbar', `${this.scroller.offsetHeight - this.scroller.clientHeight}px`);
        if (this.maxShift > 0) {
            bar.setAttribute('data-shown', '');
            bar.firstElementChild.style.width = `${bar.clientWidth + this.maxShift}px`;
        } else {
            bar.removeAttribute('data-shown');
        }

        this.setShift(this.shift);
    }

    setShift(value) {
        this.applyShift(clampShift(value, this.maxShift));
        const bar = this.part('tablebar');
        if (bar && (Math.abs(bar.scrollLeft - this.shift) > 0.5)) {
            bar.scrollLeft = this.shift;
        }
    }

    applyShift(shift) {
        this.shift = shift;
        for (const name of ['corner', 'table']) {
            this.part(name)?.style.setProperty('--mussel-gantt-shift', `${-shift}px`);
        }

        if (this.sink) {
            this.placeSink();
        }
    }

    barScrolled(e) {
        if (e.target?.classList?.contains('mussel-gantt-tablebar')) {
            this.applyShift(clampShift(e.target.scrollLeft, this.maxShift));
        }
    }

    wheel(e) {
        if (e.ctrlKey || e.altKey) {
            if (this.part('body')) {
                e.preventDefault();
                this.wheelZoom(e);
            }

            return;
        }

        if (!e.target.closest('.mussel-gantt-table, .mussel-gantt-corner')) {
            return;
        }

        const scale = wheelDelta(e, this.scroller.clientWidth);
        const dx = (e.shiftKey ? (e.deltaX || e.deltaY) : e.deltaX) * scale;
        if (dx === 0) {
            return;
        }

        e.preventDefault();
        this.setShift(this.shift + dx);
        if (!e.shiftKey && (e.deltaY !== 0)) {
            this.scroller.scrollTop += e.deltaY * scale;
        }
    }

    beginZoom(offset) {
        const d = this.data();
        this.zoom = {
            base: d.dayWidth,
            scale: 1,
            anchor: (this.scroller.scrollLeft + offset) / d.dayWidth,
            offset,
            origin: d.origin,
            timer: 0,
            sent: false,
            width: d.dayWidth
        };
        this.scroller.classList.add('mussel-gantt-zooming');
        return this.zoom;
    }

    wheelZoom(e) {
        if (this.zoom?.sent || this.drag) {
            return;
        }

        if (!this.zoom) {
            const rect = this.scroller.getBoundingClientRect();
            this.beginZoom(Math.max(0, e.clientX - rect.left - this.tableWidth()));
        }

        const zoom = this.zoom;
        const factor = e.deltaY < 0 ? WheelStep : 1 / WheelStep;
        this.scaleZoom(zoom.base * zoom.scale * factor);
        clearTimeout(zoom.timer);
        zoom.timer = setTimeout(() => this.settleZoom(), ZoomSettle);
    }

    scaleZoom(width) {
        const zoom = this.zoom;
        const limited = Math.min(this.maxDayWidth(), Math.max(this.options.minDayWidth, width));
        zoom.scale = limited / zoom.base;
        this.applyZoom();
    }

    zoomCommand(name) {
        if (this.zoom || !this.part('body')) {
            return;
        }

        const d = this.data();
        const width = Math.max(1, this.scroller.clientWidth - this.tableWidth());
        if (name === 'ZoomToFit') {
            const hourly = Boolean(this.state.hourly);
            const start = Number(this.root.dataset.projectStart) / (hourly ? DayMinutes : 1);
            const finish = Number(this.root.dataset.projectFinish) / (hourly ? DayMinutes : 1);
            const pad = hourly ? Math.max(1 / 24, (finish - start) / 20) : 1;
            const span = hourly ? finish - start + (2 * pad) : finish - start + 3;
            const target = Math.min(this.maxDayWidth(), Math.max(this.options.minDayWidth, width / span));
            const zoom = this.beginZoom(0);
            zoom.anchor = start - pad - d.origin;
            zoom.offset = 0;
            this.scaleZoom(target);
            this.settleZoom(true);
            return;
        }

        const target = name === 'ZoomIn' ? d.dayWidth * KeyZoomStep : name === 'ZoomOut' ? d.dayWidth / KeyZoomStep : this.options.defaultDayWidth;
        this.beginZoom(width / 2);
        this.scaleZoom(target);
        this.settleZoom(true);
    }

    applyZoom() {
        const zoom = this.zoom;
        const origin = `${zoom.anchor * zoom.base}px 0`;
        for (const element of this.root.querySelectorAll('.mussel-gantt-scale, .mussel-gantt-chart')) {
            element.style.transformOrigin = origin;
            element.style.transform = `scaleX(${zoom.scale})`;
        }

        this.scroller.style.setProperty('--mussel-gantt-inverse', String(1 / zoom.scale));
        const scale = this.textSize / BaseTextSize;
        const hourly = Boolean(this.state.hourly);
        const hidden = hiddenRows(zoom.base / scale, (zoom.base * zoom.scale) / scale, hourly ? this.options.hourBandLimits ?? HourBandLimits : this.options.bandLimits, hourly ? 2 : 0);
        this.scroller.classList.toggle('mussel-gantt-hide-lower', hidden.lower);
        this.scroller.classList.toggle('mussel-gantt-hide-upper', hidden.upper);
    }

    maxDayWidth() {
        return this.state.maxDayWidth || this.options.maxDayWidth;
    }

    settleZoom(force) {
        const zoom = this.zoom;
        if (!zoom) {
            return;
        }

        const width = zoom.base * zoom.scale;
        if ((Math.abs(zoom.scale - 1) < 1e-6) && !force) {
            this.endZoom();
            return;
        }

        if (Math.abs(zoom.scale - 1) < 1e-6) {
            this.endZoom();
            this.scroller.scrollLeft = (zoom.anchor * zoom.base) - zoom.offset;
            return;
        }

        const span = Math.max(1, (this.scroller.clientWidth - this.tableWidth()) / width);
        const left = zoom.anchor - (zoom.offset / width);
        const first = Math.floor(left);
        const last = Math.ceil(left + span);
        const days = last - first + 1;
        zoom.sent = true;
        zoom.width = Math.round(width * 100) / 100;
        this.call('ZoomAsync', zoom.origin, width, Math.max(0, first - days), last + days).then(applied => {
            if ((this.zoom !== zoom) || (typeof applied !== 'number')) {
                return;
            }

            zoom.width = applied;
            if (Math.abs(this.data().dayWidth - applied) < 0.01) {
                this.rendered();
            }
        });
    }

    endZoom() {
        const zoom = this.zoom;
        if (zoom) {
            clearTimeout(zoom.timer);
        }

        this.zoom = null;
        for (const element of this.root.querySelectorAll('.mussel-gantt-scale, .mussel-gantt-chart')) {
            element.style.transform = '';
            element.style.transformOrigin = '';
        }

        this.scroller.style.removeProperty('--mussel-gantt-inverse');
        this.scroller.classList.remove('mussel-gantt-zooming', 'mussel-gantt-hide-lower', 'mussel-gantt-hide-upper');
    }

    ensureLayers() {
        const overlay = this.part('overlay');
        if (overlay === this.overlay) {
            return;
        }

        this.overlay = overlay;
        this.layers = {};
        if (!overlay) {
            return;
        }

        for (const name of ['links', 'targets', 'ghosts', 'temp', 'handles']) {
            const layer = svg('g', `mussel-gantt-layer-${name}`);
            overlay.append(layer);
            this.layers[name] = layer;
        }
    }

    point(e) {
        const body = this.part('body');
        const rect = body.getBoundingClientRect();
        return { x: e.clientX - rect.left, y: e.clientY - rect.top };
    }

    clientOf(x, y) {
        const rect = this.part('body').getBoundingClientRect();
        return { x: rect.left + x, y: rect.top + y };
    }

    barElement(id) {
        return this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-task[data-id="${CSS.escape(id)}"]`);
    }

    rowElement(id) {
        return this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[data-id="${CSS.escape(id)}"]`);
    }

    taskOf(bar) {
        const d = bar.dataset;
        return {
            id: d.id,
            element: bar,
            row: Number(d.row),
            lane: Number(d.lane ?? 0),
            start: Number(d.start),
            finish: Number(d.finish),
            progress: Number(d.progress ?? 0),
            calendar: d.calendar,
            times: d.times ? d.times.split(' ').map(Number) : null,
            permissions: d.perm === undefined ? Permission.all : Number(d.perm),
            group: bar.classList.contains('mussel-gantt-group'),
            milestone: bar.classList.contains('mussel-gantt-milestone'),
            dot: bar.classList.contains('mussel-gantt-dot'),
            manual: bar.classList.contains('mussel-gantt-manual'),
            height: parseFloat(getComputedStyle(bar).getPropertyValue('--mussel-gantt-bar-height')) || this.barHeight
        };
    }

    geometry(task) {
        const d = this.data();
        const top = this.rowTop(task.row, d) + ((task.lane ?? 0) * d.rowHeight);
        const middle = top + (d.rowHeight / 2);
        if (task.milestone || task.dot) {
            const center = this.startX(task.start, d) + (this.state.hourly ? 0 : d.dayWidth / 2);
            const half = d.rowHeight * this.barHeight / 2;
            return { left: center - half, right: center + half, top: middle - half, bottom: middle + half, middle, rowTop: top };
        }

        const height = d.rowHeight * (task.height ?? this.barHeight);
        return {
            left: this.startX(task.start, d),
            right: this.finishX(task.finish, d),
            top: middle - (height / 2),
            bottom: middle + (height / 2),
            middle,
            rowTop: top
        };
    }

    startX(value, d = this.data()) {
        return ((this.state.hourly ? value / DayMinutes : value) - d.origin) * d.dayWidth;
    }

    finishX(value, d = this.data()) {
        return ((this.state.hourly ? value / DayMinutes : value + 1) - d.origin) * d.dayWidth;
    }

    valueAt(x, d = this.data()) {
        const position = d.origin + (x / d.dayWidth);
        return this.state.hourly ? position * DayMinutes : position;
    }

    timeUnit(d = this.data()) {
        return timeStep(d.dayWidth, this.textSize, this.options.hourBandLimits);
    }

    rowAt(y) {
        const d = this.data();
        return rowAtUnit(d.tops, y / d.rowHeight);
    }

    barsAt(row, y) {
        const d = this.data();
        const lane = Math.floor((y - this.rowTop(row, d)) / d.rowHeight);
        const selector = lane > 0 ? `[data-lane="${lane}"]` : ':not([data-lane])';
        return this.root.querySelectorAll(`.mussel-gantt-chart .mussel-gantt-task[data-row="${row}"][data-id]${selector}`);
    }

    editable() {
        return !this.state.readOnly && !this.waiting && !this.preview;
    }

    allows(task, permission) {
        return !this.state.readOnly && ((task.permissions & permission) === permission);
    }

    hitTest(p, touch) {
        const row = this.rowAt(p.y);
        const d = this.data();
        const handle = this.linkHandleAt(p, touch);
        if (handle) {
            return handle;
        }

        const bars = this.barsAt(row, p.y);
        for (const bar of bars) {
            const task = this.taskOf(bar);
            const zone = this.zoneOf(task, p, touch);
            if (zone) {
                return { kind: 'bar', task, zone };
            }
        }

        const link = this.linkAt(p, touch);
        if (link) {
            return { kind: 'link', ...link };
        }

        if ((row === d.rows - 1) && this.state.adds && (bars.length === 0)) {
            return { kind: 'empty', row };
        }

        return { kind: 'background', row };
    }

    zoneOf(task, p, touch) {
        const g = this.geometry(task);
        const radius = touch ? TouchConnectorRadius : ConnectorRadius;
        const linking = this.state.dependencies && this.allows(task, Permission.dependencies) && (!touch || this.isSelected(task.id, task.row));
        if (linking) {
            if (Math.hypot(p.x - (g.left - ConnectorGap), p.y - g.middle) <= radius) {
                return 'link-start';
            }

            if (Math.hypot(p.x - (g.right + ConnectorGap), p.y - g.middle) <= radius) {
                return 'link-finish';
            }
        }

        if ((p.x < g.left - 2) || (p.x > g.right + 2) || (p.y < g.rowTop) || (p.y > g.rowTop + this.data().rowHeight)) {
            return null;
        }

        const normal = !task.group && !task.milestone;
        if (normal && this.allows(task, Permission.progress)) {
            const done = this.doneX(task, g);
            if ((Math.abs(p.x - done) <= (touch ? 10 : 5)) && (p.y >= g.bottom - (touch ? 10 : 5))) {
                return 'progress';
            }
        }

        if (normal && !task.dot && this.allows(task, Permission.dates)) {
            const width = g.right - g.left;
            const edge = width < NarrowBar ? width / 3 : EdgeWidth;
            if (p.x <= g.left + edge) {
                return 'start';
            }

            if (p.x >= g.right - edge) {
                return 'finish';
            }
        }

        return this.allows(task, Permission.dates) ? 'move' : 'select';
    }

    doneX(task, g = this.geometry(task)) {
        if (task.dot) {
            return g.left + ((g.right - g.left) * task.progress / 100);
        }

        return this.progressX(task, task.progress);
    }

    progressX(task, progress, times = task.times) {
        if (this.state.hourly) {
            return this.startX(timeDonePosition(this.timeCalendarOf(task), task, progress));
        }

        return this.startX(times ? dayDonePosition(this.timeCalendarOf(task), task, times, progress) : donePosition(this.dayCalendarOf(task), task, progress));
    }

    links() {
        return [...this.root.querySelectorAll('.mussel-gantt-chart .mussel-gantt-link')];
    }

    linkAt(p, touch) {
        let best = null;
        const limit = touch ? TouchLinkHit : LinkHit;
        for (const path of this.links()) {
            const distance = polylineDistance(pathPoints(path.getAttribute('d') ?? ''), p.x, p.y);
            if ((distance <= limit) && (!best || (distance < best.distance))) {
                best = { distance, path, predecessor: path.dataset.from, successor: path.dataset.to, type: Number(path.dataset.type ?? 0) };
            }
        }

        return best;
    }

    linkHandleAt(p, touch) {
        if (this.state.readOnly || (this.selection.links.size !== 1)) {
            return null;
        }

        const [predecessor, successor] = splitKey([...this.selection.links][0]);
        const path = this.linkPath(predecessor, successor);
        if (!path) {
            return null;
        }

        const points = pathPoints(path.getAttribute('d') ?? '');
        const radius = touch ? TouchConnectorRadius : ConnectorRadius + 1;
        const type = Number(path.dataset.type ?? 0);
        const first = points[0];
        const last = points[points.length - 1];
        if (touch && this.removeAt(last, p)) {
            return { kind: 'remove', predecessor, successor };
        }

        if (first && (Math.hypot(p.x - first.x, p.y - first.y) <= radius) && this.allowsId(predecessor, Permission.dependencies)) {
            return { kind: 'reconnect', predecessor, successor, type, moving: 'predecessor' };
        }

        if (last && (Math.hypot(p.x - last.x, p.y - last.y) <= radius) && this.allowsId(successor, Permission.dependencies)) {
            return { kind: 'reconnect', predecessor, successor, type, moving: 'successor' };
        }

        return null;
    }

    removeAt(last, p) {
        return last && (Math.hypot(p.x - (last.x - 14), p.y - (last.y - 14)) <= TouchConnectorRadius);
    }

    allowsId(id, permission) {
        const bar = this.barElement(id);
        return bar ? this.allows(this.taskOf(bar), permission) : !this.state.readOnly;
    }

    linkPath(predecessor, successor) {
        return this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-link[data-from="${CSS.escape(predecessor)}"][data-to="${CSS.escape(successor)}"]`);
    }

    isSelected(id, row) {
        const s = this.selection;
        if (s.excluded.has(id)) {
            return false;
        }

        if (s.tasks.has(id)) {
            return true;
        }

        return (s.from >= 0) && (row >= Math.min(s.from, s.to)) && (row <= Math.max(s.from, s.to));
    }

    columns() {
        return [...this.root.querySelectorAll('.mussel-gantt-corner .mussel-gantt-colhead')].map(x => x.dataset.col);
    }

    applySelection() {
        const s = this.selection;
        for (const element of this.marked) {
            element.classList.remove('mussel-gantt-active', 'mussel-gantt-range');
        }

        this.marked = [];
        for (const row of this.root.querySelectorAll('.mussel-gantt-table .mussel-gantt-row')) {
            const id = row.dataset.id;
            const index = Number(row.getAttribute('aria-rowindex')) - 2;
            row.classList.toggle(Selected, s.rows && (id !== undefined) && this.isSelected(id, index));
        }

        for (const bar of this.root.querySelectorAll('.mussel-gantt-chart .mussel-gantt-task[data-id]')) {
            bar.classList.toggle(Selected, this.isSelected(bar.dataset.id, Number(bar.dataset.row)));
        }

        if (!s.active) {
            return;
        }

        const columns = this.columns();
        const activeRow = this.activeRowElement();
        if (!s.rows && s.cols && (s.from >= 0)) {
            const low = Math.min(s.from, s.to);
            const high = Math.max(s.from, s.to);
            const left = Math.min(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1]));
            const right = Math.max(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1]));
            for (const row of this.root.querySelectorAll('.mussel-gantt-table .mussel-gantt-row')) {
                const index = Number(row.getAttribute('aria-rowindex')) - 2;
                if ((index < low) || (index > high)) {
                    continue;
                }

                for (const cell of row.querySelectorAll('.mussel-gantt-cell')) {
                    const column = columns.indexOf(cell.dataset.col);
                    if ((column >= left) && (column <= right)) {
                        cell.classList.add('mussel-gantt-range');
                        this.marked.push(cell);
                    }
                }
            }
        }

        const cell = activeRow?.querySelector(`.mussel-gantt-cell[data-col="${CSS.escape(s.active.col ?? '')}"]`);
        if (cell) {
            cell.classList.add('mussel-gantt-active');
            this.marked.push(cell);
        }

        if (this.sink) {
            this.placeSink();
        }
    }

    activeRowElement() {
        const active = this.selection.active;
        if (!active) {
            return null;
        }

        if (active.id) {
            const row = active.row >= 0 ? this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[aria-rowindex="${active.row + 2}"]`) : null;
            return row?.dataset.id === active.id ? row : this.rowElement(active.id);
        }

        return this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[aria-rowindex="${active.row + 2}"]`);
    }

    selectionPayload() {
        const s = this.selection;
        const links = [];
        for (const key of s.links) {
            links.push(...splitKey(key));
        }

        const tasks = [...s.tasks].filter(x => !s.excluded.has(x));
        return { tasks, links, active: s.active?.id ?? null, column: s.active?.col ?? null, rows: s.rows, from: s.from, to: s.to, stamp: this.data().rowStamp, excluded: [...s.excluded] };
    }

    setSelection(next) {
        this.selection = next;
        this.applySelection();
        this.drawOverlay();
        if (!this.selectionQueued) {
            this.selectionQueued = true;
            queueMicrotask(() => {
                this.selectionQueued = false;
                this.track(this.call('SelectAsync', this.selectionPayload()));
            });
        }
    }

    selectFromHost(tasks, links, active, column, rows, activeRow) {
        const next = emptySelection();
        next.tasks = new Set(tasks ?? []);
        for (let i = 0; i + 1 < (links?.length ?? 0); i += 2) {
            next.links.add(linkKey(links[i], links[i + 1]));
        }

        const row = active ? ((activeRow >= 0) ? activeRow : this.rowIndexOf(active)) : -1;
        next.active = active ? { id: active, col: column ?? this.selection.active?.col ?? this.firstDataColumn(), row } : this.selection.active;
        next.anchor = active ? { id: active, row, col: next.active.col } : null;
        next.rows = Boolean(rows);
        this.selection = next;
        this.applySelection();
        this.drawOverlay();
    }

    rowIndexOf(id) {
        const row = this.rowElement(id);
        if (row) {
            return Number(row.getAttribute('aria-rowindex')) - 2;
        }

        const bar = this.barElement(id);
        return bar ? Number(bar.dataset.row) : -1;
    }

    firstDataColumn() {
        return this.columns().find(x => x !== 'Number') ?? this.columns()[0] ?? null;
    }

    selectCell(id, row, col, e) {
        const s = this.selection;
        const next = emptySelection();
        this.tabStart = null;
        if (e.shiftKey && s.anchor) {
            next.anchor = s.anchor;
            next.active = s.active ?? { id, row, col };
            next.from = s.anchor.row;
            next.to = row;
            next.cols = [s.anchor.col, col];
            next.focusCell = { row, col };
        } else {
            next.active = { id, row, col };
            next.anchor = { id, row, col };
            next.cols = [col, col];
            if (id) {
                next.tasks.add(id);
            }
        }

        this.setSelection(next);
    }

    selectTask(id, row, e, keepColumn) {
        const s = this.selection;
        const col = keepColumn ? (s.active?.col ?? this.firstDataColumn()) : this.firstDataColumn();
        const next = emptySelection();
        next.rows = true;
        if (e.shiftKey && s.anchor) {
            next.tasks = e.ctrlKey || e.metaKey ? new Set(s.tasks) : new Set();
            next.from = s.anchor.row;
            next.to = row;
            next.anchor = s.anchor;
            next.active = { id, row, col };
        } else if (e.ctrlKey || e.metaKey) {
            next.tasks = new Set(s.tasks);
            next.excluded = new Set(s.excluded);
            next.from = s.from;
            next.to = s.to;
            if (this.isSelected(id, row) && s.rows) {
                next.tasks.delete(id);
                if ((s.from >= 0) && (row >= Math.min(s.from, s.to)) && (row <= Math.max(s.from, s.to))) {
                    next.excluded.add(id);
                }
            } else {
                next.excluded.delete(id);
                next.tasks.add(id);
            }

            next.anchor = { id, row, col };
            next.active = { id, row, col };
        } else {
            next.tasks.add(id);
            next.anchor = { id, row, col };
            next.active = { id, row, col };
        }

        this.setSelection(next);
    }

    selectLink(predecessor, successor, e) {
        const s = this.selection;
        const next = emptySelection();
        next.active = s.active;
        next.anchor = s.anchor;
        const key = linkKey(predecessor, successor);
        if (e?.ctrlKey || e?.metaKey) {
            next.links = new Set(s.links);
            if (next.links.has(key)) {
                next.links.delete(key);
            } else {
                next.links.add(key);
            }
        } else {
            next.links.add(key);
        }

        this.setSelection(next);
    }

    clearLinks() {
        if (this.selection.links.size === 0) {
            return;
        }

        this.setSelection({ ...this.selection, links: new Set() });
    }

    collapseSelection() {
        const s = this.selection;
        if ((s.links.size === 0) && (s.from < 0) && (s.tasks.size <= 1) && (s.excluded.size === 0) && !s.rows) {
            return false;
        }

        const next = emptySelection();
        next.active = s.active;
        next.anchor = s.active ? { ...s.active } : null;
        next.cols = s.active ? [s.active.col, s.active.col] : null;
        if (s.active?.id) {
            next.tasks.add(s.active.id);
        }

        this.setSelection(next);
        return true;
    }

    drawOverlay() {
        const layers = this.layers;
        if (!layers?.handles) {
            return;
        }

        layers.links.replaceChildren();
        layers.handles.replaceChildren();
        for (const key of this.selection.links) {
            const [predecessor, successor] = splitKey(key);
            const path = this.linkPath(predecessor, successor);
            if (!path) {
                continue;
            }

            const copy = svg('path', 'mussel-gantt-link-selected');
            copy.setAttribute('d', path.getAttribute('d'));
            layers.links.append(copy);
            if ((this.selection.links.size === 1) && !this.state.readOnly) {
                const points = pathPoints(path.getAttribute('d') ?? '');
                for (const [point, id] of [[points[0], predecessor], [points[points.length - 1], successor]]) {
                    if (point && this.allowsId(id, Permission.dependencies)) {
                        const handle = svg('circle', 'mussel-gantt-link-handle');
                        handle.setAttribute('cx', point.x);
                        handle.setAttribute('cy', point.y);
                        handle.setAttribute('r', this.pointerType === 'touch' ? 7 : 4);
                        layers.handles.append(handle);
                    }
                }

                if (this.pointerType === 'touch') {
                    const last = points[points.length - 1];
                    const remove = svg('g', 'mussel-gantt-link-remove');
                    remove.setAttribute('transform', `translate(${last.x - 14},${last.y - 14})`);
                    remove.append(svg('circle'), svg('path'));
                    remove.lastChild.setAttribute('d', 'M-4 -4L4 4M4 -4L-4 4');
                    remove.firstChild.setAttribute('r', 9);
                    layers.handles.append(remove);
                }
            }
        }

        if (this.state.readOnly || this.drag) {
            return;
        }

        const shown = new Set();
        const draw = bar => {
            if (!bar || shown.has(bar.dataset.id)) {
                return;
            }

            shown.add(bar.dataset.id);
            this.drawHandles(this.taskOf(bar));
        };
        if (this.pointerType !== 'touch') {
            draw(this.hovered ? this.barElement(this.hovered) : null);
        }

        for (const bar of this.root.querySelectorAll(`.mussel-gantt-chart .mussel-gantt-task.${Selected}`)) {
            if (shown.size >= 20) {
                break;
            }

            draw(bar);
        }
    }

    drawHandles(task) {
        const g = this.geometry(task);
        const layer = this.layers.handles;
        const touch = this.pointerType === 'touch';
        if (!task.group && !task.milestone && this.allows(task, Permission.progress)) {
            const x = this.doneX(task, g);
            const size = touch ? 7 : 4;
            const knob = svg('path', 'mussel-gantt-progress-knob');
            knob.setAttribute('d', `M${x} ${g.bottom - size}L${x + size} ${g.bottom + size}L${x - size} ${g.bottom + size}Z`);
            layer.append(knob);
        }

        if (this.state.dependencies && this.allows(task, Permission.dependencies)) {
            for (const x of [g.left - ConnectorGap, g.right + ConnectorGap]) {
                const connector = svg('circle', 'mussel-gantt-connector');
                connector.setAttribute('cx', x);
                connector.setAttribute('cy', g.middle);
                connector.setAttribute('r', touch ? 7 : 4);
                layer.append(connector);
            }
        }
    }

    hover(e) {
        if ((e.pointerType === 'touch') || this.external) {
            return;
        }

        this.pointerType = e.pointerType || 'mouse';
        if (this.linking) {
            this.pointer = { x: e.clientX, y: e.clientY, alt: e.altKey };
            this.moveLinking(e);
            return;
        }

        if (this.press || this.drag || !e.target.closest?.('.mussel-gantt-body')) {
            if (!this.press && !this.drag) {
                this.setHovered(null);
                this.setCursor('');
            }

            return;
        }

        this.lastHover = e;
        if (!this.hoverFrame) {
            this.hoverFrame = requestAnimationFrame(() => {
                this.hoverFrame = 0;
                const event = this.lastHover;
                if (!event || !this.part('body')) {
                    return;
                }

                const hit = this.hitTest(this.point(event), false);
                this.setHovered(hit.kind === 'bar' ? hit.task.id : null);
                this.setCursor(this.cursorOf(hit));
            });
        }
    }

    cursorOf(hit) {
        if (hit.kind === 'bar') {
            switch (hit.zone) {
                case 'start':
                case 'finish':
                    return 'resize';
                case 'progress':
                    return 'progress';
                case 'move':
                    return 'move';
                case 'link-start':
                case 'link-finish':
                    return 'link';
                default:
                    return 'pointer';
            }
        }

        if ((hit.kind === 'link') || (hit.kind === 'remove')) {
            return 'pointer';
        }

        if (hit.kind === 'reconnect') {
            return 'link';
        }

        return hit.kind === 'empty' ? 'add' : '';
    }

    setCursor(value) {
        const body = this.part('body');
        if (!body) {
            return;
        }

        if (value) {
            body.dataset.cursor = value;
        } else {
            delete body.dataset.cursor;
        }
    }

    setHovered(id) {
        if (this.hovered === id) {
            return;
        }

        this.hovered = id;
        this.drawOverlay();
    }

    cellTitle(e) {
        const cell = e.target.closest?.('.mussel-gantt-cell');
        if (!cell || cell.classList.contains('mussel-gantt-issue') || cell.classList.contains('mussel-gantt-late')) {
            return;
        }

        const text = cell.querySelector('.mussel-gantt-text') ?? cell;
        if (text.scrollWidth > text.clientWidth + 1) {
            cell.setAttribute('title', cell.textContent.trim());
        } else {
            cell.removeAttribute('title');
        }
    }

    outsideDown(e) {
        if (this.menu && !this.menu.element.contains(e.target)) {
            this.closeMenu();
        }
    }

    down(e) {
        this.pointerType = e.pointerType || 'mouse';
        if (e.target.closest('.mussel-gantt-float')) {
            return;
        }

        if (e.pointerType === 'touch') {
            this.touchDown(e);
            return;
        }

        if (e.button !== 0) {
            return;
        }

        if (e.target.closest('.mussel-gantt-splitter')) {
            this.dragSplitter(e);
            return;
        }

        const handle = e.target.closest('[data-resize]');
        if (handle) {
            this.dragColumn(e, handle);
            return;
        }

        if (this.preview) {
            e.preventDefault();
            const indicator = e.target.closest('.mussel-gantt-indicator');
            if (indicator) {
                this.startPress(e, false, this.indicatorHit(indicator), false);
            }

            return;
        }

        if (this.editState === 'committing') {
            e.preventDefault();
            return;
        }

        this.hideReason();
        if (e.target.closest('[data-toggle], [data-toggle-resource]')) {
            return;
        }

        const cell = e.target.closest('.mussel-gantt-table .mussel-gantt-cell');
        if (cell) {
            e.preventDefault();
            this.focus();
            if (this.reorderPress(cell, e, false)) {
                return;
            }

            const select = () => this.cellDown(cell, e);
            if (this.isEditing()) {
                this.commitEdit(select);
            } else {
                select();
            }

            return;
        }

        const indicator = e.target.closest('.mussel-gantt-indicator');
        if (indicator) {
            if (this.isEditing()) {
                this.commitEdit(null, true);
            }

            this.focus();
            e.preventDefault();
            this.startPress(e, false, this.indicatorHit(indicator), false);
            return;
        }

        if (e.target.closest('.mussel-gantt-body')) {
            if (this.isEditing()) {
                this.commitEdit(null, true);
            }

            this.focus();
            e.preventDefault();
            this.bodyDown(e, false);
        }
    }

    focus() {
        if (document.activeElement !== this.sink) {
            this.sink.focus({ preventScroll: true });
        }
    }

    cellDown(cell, e) {
        const row = cell.closest('.mussel-gantt-row');
        const index = Number(row.getAttribute('aria-rowindex')) - 2;
        const id = row.dataset.id ?? null;
        if (cell.classList.contains('mussel-gantt-number')) {
            if (id) {
                this.selectTask(id, index, e, true);
            }

            return;
        }

        this.selectCell(id, index, cell.dataset.col, e);
    }

    bodyDown(e, touch) {
        const p = this.point(e);
        if (this.linking) {
            this.linkingClick(p, e, touch);
            return;
        }

        this.startPress(e, touch, this.hitTest(p, touch), false);
    }

    startPress(e, touch, hit, table) {
        this.pointer = { x: e.clientX, y: e.clientY, alt: e.altKey };
        this.press = {
            pointerId: e.pointerId,
            start: this.point(e),
            client: { x: e.clientX, y: e.clientY },
            hit,
            touch,
            armed: !touch,
            moved: false,
            scroll: { left: this.scroller.scrollLeft, top: this.scroller.scrollTop },
            shift: this.shift,
            overTable: table,
            version: this.data().version,
            rowStamp: this.data().rowStamp,
            event: e
        };
        const target = table ? window : this.scroller;
        if (!table) {
            try {
                target.setPointerCapture(e.pointerId);
            } catch {
            }
        }

        const move = ev => {
            if (ev.pointerId === e.pointerId) {
                this.pressMove(ev);
            }
        };
        const up = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            cleanup();
            this.pressUp(ev, ev.type === 'pointerup');
        };
        const cleanup = () => {
            target.removeEventListener('pointermove', move);
            target.removeEventListener('pointerup', up);
            target.removeEventListener('pointercancel', up);
            target.removeEventListener('lostpointercapture', up);
            if (this.scroller.hasPointerCapture?.(e.pointerId)) {
                this.scroller.releasePointerCapture(e.pointerId);
            }
        };
        this.press.cleanup = cleanup;
        target.addEventListener('pointermove', move);
        target.addEventListener('pointerup', up);
        target.addEventListener('pointercancel', up);
        target.addEventListener('lostpointercapture', up);
        if (touch) {
            this.press.timer = setTimeout(() => this.longPress(), LongPress);
        }
    }

    pressMove(e) {
        const press = this.press;
        if (!press) {
            return;
        }

        this.pointer = { x: e.clientX, y: e.clientY, alt: e.altKey };
        const dx = e.clientX - press.client.x;
        const dy = e.clientY - press.client.y;
        if (this.drag) {
            this.moveDrag(e);
            return;
        }

        if (press.panning) {
            this.pan(press, dx, dy);
            return;
        }

        const distance = Math.hypot(dx, dy);
        if (press.touch && !press.armed) {
            if (distance > TouchSlop) {
                clearTimeout(press.timer);
                press.panning = true;
                press.moved = true;
                this.pan(press, dx, dy);
            }

            return;
        }

        if (distance <= (press.touch ? TouchSlop : DragThreshold)) {
            return;
        }

        press.moved = true;
        if (!this.beginDrag(press, e)) {
            press.panning = true;
            this.pan(press, dx, dy);
        }
    }

    pan(press, dx, dy) {
        if (press.overTable) {
            this.setShift(press.shift - dx);
            this.scroller.scrollTop = press.scroll.top - dy;
            return;
        }

        this.scroller.scrollLeft = press.scroll.left - dx;
        this.scroller.scrollTop = press.scroll.top - dy;
    }

    longPress() {
        const press = this.press;
        if (!press || press.moved || (press.hit.kind === 'indicator') || this.preview) {
            return;
        }

        press.armed = true;
        if (press.hit.kind !== 'row') {
            press.hit = this.hitTest(press.start, true);
        }

        this.root.classList.add('mussel-gantt-armed');
    }

    pressUp(e, done) {
        const press = this.press;
        this.press = null;
        clearTimeout(press?.timer);
        this.root.classList.remove('mussel-gantt-armed');
        this.stopEdge();
        if (!press) {
            return;
        }

        if (this.drag) {
            if (done) {
                this.moveDrag(e);
                this.endDrag(e);
            } else {
                this.cancelDrag();
            }

            return;
        }

        if (!press.moved && done) {
            this.tap(press, e);
        }
    }

    tap(press, e) {
        const hit = press.hit;
        if (this.preview && (hit.kind !== 'indicator')) {
            return;
        }

        switch (hit.kind) {
            case 'row':
                this.selectTask(hit.id, hit.row, e, true);
                return;
            case 'bar':
                if (((hit.zone === 'link-start') || (hit.zone === 'link-finish')) && this.editable()) {
                    this.startLinking(hit.task, hit.zone === 'link-start' ? 'start' : 'finish', press.start);
                    return;
                }

                this.selectTask(hit.task.id, hit.task.row, e, true);
                this.pointerEvent(false, ElementKind.bar, hit.task.id, null, null, press.start, e);
                return;
            case 'link':
            case 'reconnect':
                this.selectLink(hit.predecessor, hit.successor, e);
                this.pointerEvent(false, ElementKind.dependency, null, hit.predecessor, hit.successor, press.start, e);
                return;
            case 'remove':
                this.runCommand(this.command('Delete'));
                return;
            case 'indicator':
                this.reveal(hit.left, hit.row, false);
                return;
            default:
                this.clearLinks();
                this.pointerEvent(false, hit.kind === 'empty' ? ElementKind.row : ElementKind.background, null, null, null, press.start, e);
        }
    }

    pointerEvent(doubleClick, kind, taskId, predecessor, successor, p, e) {
        if (!this.state.clicks) {
            return;
        }

        const day = p ? Math.floor(this.valueAt(p.x)) : null;
        this.call('PointerAsync', doubleClick, kind, taskId, predecessor, successor, day, e.shiftKey, e.ctrlKey, e.altKey, e.metaKey);
    }

    beginDrag(press, e) {
        const hit = press.hit;
        if (!this.editable()) {
            return false;
        }

        if (hit.kind === 'row') {
            this.beginReorder(press, e);
            return true;
        }

        if (hit.kind === 'bar') {
            switch (hit.zone) {
                case 'move':
                case 'start':
                case 'finish':
                case 'progress':
                    this.beginBarDrag(hit.task, hit.zone, press, e);
                    return true;
                case 'link-start':
                case 'link-finish':
                    this.beginConnect(hit.task, hit.zone === 'link-start' ? 'start' : 'finish', press, null);
                    return true;
                default:
                    return false;
            }
        }

        if (hit.kind === 'reconnect') {
            this.beginReconnect(hit, press);
            return true;
        }

        if (hit.kind === 'empty') {
            this.beginNewTask(hit.row, press, e);
            return true;
        }

        return false;
    }

    tag(text, x, y, bad, count, holder = this.drag) {
        const client = this.clientOf(x, y);
        return this.clientTag(text, client.x, client.y, bad, count, holder);
    }

    clientTag(text, x, y, bad, count, holder = this.drag) {
        let tag = holder?.tag;
        if (!tag) {
            tag = html('div', 'mussel-gantt-tag');
            this.float().append(tag);
            if (holder) {
                holder.tag = tag;
            }
        }

        tag.textContent = text;
        if (count >= 2) {
            const badge = html('span', 'mussel-gantt-tag-count');
            badge.textContent = String(count);
            tag.prepend(badge);
        }

        tag.classList.toggle('mussel-gantt-tag-bad', Boolean(bad));
        tag.style.left = `${Math.round(x)}px`;
        tag.style.top = `${Math.round(y)}px`;
        return tag;
    }

    float() {
        return this.part('float') ?? this.root;
    }

    dateText(day) {
        return formatDate(day, this.texts);
    }

    rangeText(start, finish, milestone, task, zone, alt, times = null) {
        if (this.state.hourly) {
            if (milestone || (start === finish)) {
                return formatDateTime(start, milestone, this.texts);
            }

            const calendar = task ? this.timeCalendarOf(task) : this.timeCalendar;
            const unit = this.state.durationUnit ?? 1;
            const value = unit === 0 ? calendar.days(finish) - calendar.days(start) : (calendar.work(finish) - calendar.work(start)) / (unit === 1 ? 60 : 1);
            return `${formatDateTime(start, false, this.texts)} – ${formatDateTime(finish, true, this.texts)}  ${formatDuration(value, unit, this.texts)}`;
        }

        if (milestone) {
            return this.dateText(start);
        }

        const calendar = task ? this.timeCalendarOf(task) : this.timeCalendar;
        const [first, last] = times ?? dayRangeTimes(calendar, task, start, finish, zone, alt);
        const unit = this.state.durationUnit ?? 0;
        const value = unit === 0 ? calendar.days(last) - calendar.days(first) : (calendar.work(last) - calendar.work(first)) / (unit === 1 ? 60 : 1);
        return `${this.dateText(start)} – ${this.dateText(finish)}  ${formatDuration(value, unit, this.texts)}`;
    }

    ghostOf(task) {
        const original = task.element;
        const ghost = original.cloneNode(true);
        ghost.querySelector('title')?.remove();
        ghost.querySelector('.mussel-gantt-label')?.remove();
        for (const late of ghost.querySelectorAll('.mussel-gantt-hatch, .mussel-gantt-late, .mussel-gantt-diamond-late, .mussel-gantt-critical-mark, .mussel-gantt-slack-dashes, .mussel-gantt-slack, .mussel-gantt-slack-end, .mussel-gantt-deadline')) {
            late.remove();
        }
        ghost.classList.add('mussel-gantt-ghost');
        ghost.classList.remove(Selected, 'mussel-gantt-off-path');
        this.layers.ghosts.append(ghost);
        original.classList.add('mussel-gantt-dragging');
        return ghost;
    }

    shapeGhost(ghost, task, start, finish, progress, zone = 'move', alt = false, times = null) {
        const d = this.data();
        const rowY = this.rowTop(task.row, d) + ((task.lane ?? 0) * d.rowHeight);
        if (task.milestone || task.dot || task.group) {
            ghost.setAttribute('transform', `translate(${this.startX(start, d) - this.startX(task.start, d)},${rowY})`);
            return;
        }

        ghost.setAttribute('transform', `translate(0,${rowY})`);
        const left = this.startX(start, d);
        const right = this.finishX(finish, d);
        const moved = (start !== task.start) || (finish !== task.finish);
        const span = times ?? (!this.state.hourly && task.times && moved ? dayRangeTimes(this.timeCalendarOf(task), task, start, finish, zone, alt) : task.times);
        const done = this.progressX({ ...task, start, finish }, progress, span);
        for (const rect of ghost.querySelectorAll('.mussel-gantt-rest, .mussel-gantt-frame')) {
            rect.setAttribute('x', left);
            rect.setAttribute('width', Math.max(0, right - left));
        }

        let doneRect = ghost.querySelector('.mussel-gantt-done');
        if (!doneRect && (progress > 0)) {
            doneRect = svg('rect', 'mussel-gantt-done');
            ghost.querySelector('.mussel-gantt-rest')?.after(doneRect);
        }

        if (doneRect) {
            doneRect.setAttribute('x', left);
            doneRect.setAttribute('width', Math.max(0, done - left));
        }
    }

    beginBarDrag(task, zone, press, e) {
        this.setHovered(null);
        const ghost = this.ghostOf(task);
        task.key = shadowKey(task);
        this.drag = { kind: 'bar', zone, task, ghost, press, start: task.start, finish: task.finish, progress: task.progress, moved: false, others: [], copies: [], count: 1, steps: 0, refused: null, row: task.row, lane: task.lane ?? 0 };
        if (this.state.byResource && (zone === 'move')) {
            this.drag.drops = this.loadDrops(task, press.rowStamp);
        }

        if ((zone === 'move') && (task.group || this.isSelected(task.id, task.row))) {
            this.drag.targets = this.loadMove(task.id);
        }

        this.shadowMoved(this.drag);
        this.root.classList.add('mussel-gantt-dragging-root');
        this.drawOverlay();
        this.moveDrag(e);
    }

    loadDrops(task, rowStamp) {
        const holder = { value: null };
        this.dotnet.invokeMethodAsync('DropRows', task.id, task.row, rowStamp)
            .then(value => {
                holder.value = value?.marks ? { marks: value.marks, calendars: value.calendars, definitions: value.definitions.map(calendarPair) } : null;
                if ((this.drag?.drops === holder) && this.pointer) {
                    this.moveDrag({ clientX: this.pointer.x, clientY: this.pointer.y, altKey: this.pointer.alt });
                }
            })
            .catch(() => { });
        return holder;
    }

    dropTarget(drag, p) {
        const task = drag.task;
        const d = this.data();
        const marks = drag.drops?.value?.marks;
        const kept = { row: task.row, lane: task.lane ?? 0 };
        if (!marks || (drag.count > 1) || (d.rowStamp !== drag.press.rowStamp)) {
            return kept;
        }

        const row = this.rowAt(p.y);
        if ((row < 0) || (row >= marks.length) || (marks[row] !== '1')) {
            return kept;
        }

        const units = unitTop(d.tops, row + 1) - unitTop(d.tops, row);
        const lane = Math.max(0, Math.min(units - 1, Math.floor((p.y - this.rowTop(row, d)) / d.rowHeight)));
        return { row, lane };
    }

    dropCalendars(drag, row) {
        const drops = drag.drops?.value;
        const index = drops && (row !== drag.task.row) ? drops.calendars[row] : -1;
        return index >= 0 ? drops.definitions[index] : null;
    }

    loadMove(id) {
        const holder = { value: null };
        this.dotnet.invokeMethodAsync('MoveTargets', id, this.selectionPayload())
            .then(value => {
                holder.value = value;
                const drag = this.drag;
                if (drag?.targets !== holder) {
                    return;
                }

                drag.count = value.count;
                if (value.reason) {
                    drag.refused = value.reason;
                    this.dropShadows(drag);
                    this.root.classList.add('mussel-gantt-refusing');
                } else {
                    this.shadowMoved(drag);
                }

                if (this.pointer) {
                    this.moveDrag({ clientX: this.pointer.x, clientY: this.pointer.y, altKey: this.pointer.alt });
                }
            })
            .catch(() => { });
        return holder;
    }

    shadowMoved(drag) {
        const value = drag.targets?.value;
        if (drag.refused || (!value && !this.state.byResource)) {
            return;
        }

        const ids = value?.ids ? new Set(value.ids) : null;
        const known = new Map([drag.task, ...drag.others, ...drag.copies].map(x => [x.key, x]));
        for (const bar of this.root.querySelectorAll('.mussel-gantt-chart .mussel-gantt-task[data-id]')) {
            const id = bar.dataset.id;
            const shadow = known.get(shadowKey({ id, row: Number(bar.dataset.row), lane: Number(bar.dataset.lane ?? 0) }));
            if (shadow) {
                if (shadow.element !== bar) {
                    shadow.element = bar;
                    bar.classList.add('mussel-gantt-dragging');
                }
            } else if (this.state.byResource && (id === drag.task.id)) {
                const copy = this.shadowOf(bar);
                drag.copies.push(copy);
                this.shapeGhost(copy.ghost, copy, drag.start, drag.finish, drag.progress, drag.zone, Boolean(drag.alt));
            } else if (value && (ids ? ids.has(id) : runAt(value.rows, Number(bar.dataset.row)))) {
                const other = this.shadowOf(bar);
                drag.others.push(other);
                this.shapeShadow(drag, other);
            }
        }
    }

    shadowOf(bar) {
        const shadow = this.taskOf(bar);
        shadow.key = shadowKey(shadow);
        shadow.ghost = this.ghostOf(shadow);
        return shadow;
    }

    shapeShadow(drag, other) {
        const alt = Boolean(drag.alt);
        if (this.state.hourly) {
            const moved = shiftTimes(this.timeCalendarOf(other), other, drag.steps, drag.start - drag.task.start, alt);
            this.shapeGhost(other.ghost, other, moved.start, moved.finish, other.progress, 'move', alt);
            return;
        }

        const moved = shiftDates(this.dayCalendarOf(other), other, drag.steps, drag.start - drag.task.start, alt);
        const times = other.times && !alt ? shiftRangeTimes(this.timeCalendarOf(other), other.times, drag.steps) : null;
        this.shapeGhost(other.ghost, other, moved.start, moved.finish, other.progress, 'move', alt, times);
    }

    dropShadows(drag) {
        drag.ghost?.remove();
        drag.task?.element?.classList.remove('mussel-gantt-dragging');
        for (const other of [...(drag.others ?? []), ...(drag.copies ?? [])]) {
            other.ghost.remove();
            other.element.classList.remove('mussel-gantt-dragging');
        }

        drag.others = [];
        drag.copies = [];
    }

    moveDrag(e) {
        const drag = this.drag;
        if (!drag) {
            return;
        }

        this.pointer = { x: e.clientX, y: e.clientY, alt: e.altKey };
        drag.alt = e.altKey;
        drag.moved = true;
        const p = this.point(e);
        switch (drag.kind) {
            case 'bar':
                this.moveBar(drag, p, e.altKey);
                this.edge(e, Boolean(drag.drops?.value) && (drag.count <= 1));
                break;
            case 'new':
                this.moveNewTask(drag, p, e.altKey);
                this.edge(e, false);
                break;
            case 'connect':
            case 'reconnect':
                this.moveConnect(drag, p);
                this.edge(e, true);
                break;
            case 'row':
                this.moveReorder(drag, e);
                this.edge(e, true, false);
                break;
            case 'fill':
                this.moveFill(drag, e);
                this.edge(e, true, false);
                break;
            default:
                break;
        }
    }

    moveBar(drag, p, alt) {
        if (drag.refused) {
            this.tag(drag.refused, p.x + 12, p.y + 12, true);
            return;
        }

        const d = this.data();
        const task = drag.task;
        const dx = p.x - drag.press.start.x;
        const days = dx / d.dayWidth;
        let result;
        if (drag.zone === 'progress') {
            const g = this.geometry(task);
            const progress = task.dot
                ? Math.max(0, Math.min(100, Math.round((p.x - g.left) * 100 / Math.max(1, g.right - g.left))))
                : this.state.hourly ? timeProgressAt(this.timeCalendarOf(task), task, this.valueAt(p.x, d))
                    : task.times ? dayProgressAt(this.timeCalendarOf(task), task, task.times, d.origin + (p.x / d.dayWidth)) : progressAt(this.dayCalendarOf(task), task, d.origin + (p.x / d.dayWidth));
            drag.progress = progress;
            this.shapeGhost(drag.ghost, task, task.start, task.finish, progress);
            for (const copy of drag.copies) {
                this.shapeGhost(copy.ghost, copy, task.start, task.finish, progress);
            }

            const g2 = this.geometry(task);
            this.tag(`${progress}%`, this.doneX({ ...task, progress }, g2), g2.top, false);
            return;
        }

        if (this.state.hourly) {
            result = this.timeResult(drag, dx, alt, d);
        } else if (drag.zone === 'move') {
            const delta = d.dayWidth < CoarseDayWidth ? Math.round(days / 7) * 7 : Math.round(days);
            result = moveDates(this.dayCalendarOf(task), task, delta, alt);
        } else {
            const delta = d.dayWidth < CoarseDayWidth ? Math.round(days / 7) * 7 : Math.round(days);
            const calendar = this.dayCalendarOf(task);
            result = drag.zone === 'start' ? startDates(calendar, task, task.start + delta, alt) : finishDates(calendar, task, task.finish + delta, alt);
        }

        drag.start = result.start;
        drag.finish = result.finish;
        const target = drag.zone === 'move' ? this.dropTarget(drag, p) : { row: task.row, lane: task.lane ?? 0 };
        drag.row = target.row;
        drag.lane = target.lane;
        const calendars = drag.zone === 'move' ? this.dropCalendars(drag, target.row) : null;
        const placed = { ...task, row: target.row, lane: target.lane, calendars };
        let times = null;
        if (calendars && !task.milestone && !task.group) {
            const before = this.timeCalendarOf(task);
            const span = this.state.hourly ? [result.start, result.finish] : dayRangeTimes(before, task, result.start, result.finish, drag.zone, alt);
            const recounted = task.manual ? span : recountTimes(before, calendars.time, span[0], span[1]);
            result = this.state.hourly ? { start: recounted[0], finish: recounted[1] } : { start: Math.floor(recounted[0] / DayMinutes), finish: endDayOf(recounted[1]) };
            times = this.state.hourly ? null : recounted;
        }

        this.shapeGhost(drag.ghost, placed, result.start, result.finish, task.progress, drag.zone, alt, times);
        for (const copy of drag.copies) {
            this.shapeGhost(copy.ghost, { ...copy, calendars }, result.start, result.finish, task.progress, drag.zone, alt, times);
        }

        if (drag.zone === 'move') {
            drag.steps = this.state.hourly ? this.timeCalendar.work(drag.start) - this.timeCalendar.work(task.start) : workingSteps(this.calendar, task.start, drag.start);
            for (const other of drag.others) {
                this.shapeShadow(drag, other);
            }
        }

        const g = this.geometry({ ...placed, start: result.start, finish: result.finish });
        this.tag(this.rangeText(result.start, result.finish, task.milestone, placed, drag.zone, alt, times), g.left, g.top, false, drag.count);
    }

    timeResult(drag, dx, alt, d) {
        const task = drag.task;
        const calendar = this.timeCalendarOf(task);
        const unit = this.timeUnit(d);
        const end = drag.zone === 'finish';
        const value = end ? task.finish : task.start;
        const minutes = dx * DayMinutes / d.dayWidth;
        let target;
        if (unit > 0) {
            target = Math.round((value + minutes) / unit) * unit;
        } else {
            const days = minutes / DayMinutes;
            target = shiftDays(calendar, value, d.dayWidth < CoarseDayWidth ? Math.round(days / 7) * 7 : Math.round(days), end, alt);
        }

        if (drag.zone === 'move') {
            return moveTimes(calendar, task, target, alt);
        }

        return end ? finishTimes(calendar, task, target, alt, unit) : startTimes(calendar, task, target, alt, unit);
    }

    endDrag(e) {
        const drag = this.drag;
        if (!drag) {
            return;
        }

        this.stopEdge();
        if (drag.kind === 'bar') {
            this.endBar(drag, e);
        } else if (drag.kind === 'new') {
            this.endNewTask(drag, e);
        } else if (drag.kind === 'row') {
            this.endReorder(drag, e);
        } else if (drag.kind === 'fill') {
            this.endFill(drag, e);
        } else {
            this.endConnect(drag, e);
        }
    }

    finishDrag() {
        const drag = this.drag;
        this.drag = null;
        this.root.classList.remove('mussel-gantt-dragging-root', 'mussel-gantt-reordering', 'mussel-gantt-refusing');
        drag?.tag?.remove();
        drag?.frame?.remove();
        if ((drag?.kind === 'fill') && !drag.keep) {
            this.clearFillSpace();
        }

        this.layers?.targets?.replaceChildren();
        this.layers?.temp?.replaceChildren();
        this.drawOverlay();
        return drag;
    }

    cancelDrag() {
        const drag = this.drag;
        if (!drag) {
            if (this.press) {
                this.press.cleanup?.();
                clearTimeout(this.press.timer);
                this.press = null;
            }

            return;
        }

        this.press?.cleanup?.();
        this.press = null;
        this.stopEdge();
        this.dropShadows(drag);
        drag.line?.remove();
        drag.path?.classList.remove('mussel-gantt-reconnecting');
        this.finishDrag();
    }

    endBar(drag, e) {
        const task = drag.task;
        this.finishDrag();
        const point = { x: e.clientX, y: e.clientY };
        if (drag.refused) {
            this.showReason(drag.refused, point);
            return;
        }

        const reassigned = drag.row !== task.row;
        const changed = drag.zone === 'progress' ? drag.progress !== task.progress : (drag.start !== task.start) || (drag.finish !== task.finish) || reassigned;
        if (!changed) {
            this.dropShadows(drag);
            return;
        }

        const value = drag.zone === 'progress' ? drag.progress : drag.zone === 'finish' ? drag.finish : drag.start;
        const shadows = [...drag.others, ...drag.copies];
        const entry = this.entry([drag.ghost, ...shadows.map(x => x.ghost)], [task.element, ...shadows.map(x => x.element)], point);
        if (reassigned) {
            this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitReassignAsync', task.id, value, Boolean(drag.alt), drag.press.version, task.row, drag.row, drag.press.rowStamp, this.rejections, this.selectionPayload()));
            return;
        }

        this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitTaskAsync', drag.zone, task.id, value, Boolean(drag.alt), drag.press.version, this.rejections, this.selectionPayload()));
    }

    beginNewTask(row, press, e) {
        const d = this.data();
        const size = this.timeUnit(d) || DayMinutes;
        const day = this.state.hourly ? Math.floor(this.valueAt(press.start.x, d) / size) * size : Math.floor(d.origin + (press.start.x / d.dayWidth));
        const ghost = svg('g', 'mussel-gantt-task mussel-gantt-ghost');
        ghost.setAttribute('transform', `translate(0,${this.rowTop(row, d)})`);
        ghost.append(svg('rect', 'mussel-gantt-rest'));
        this.layers.ghosts.append(ghost);
        this.drag = { kind: 'new', row, day, start: day, finish: day, ghost, press };
        this.root.classList.add('mussel-gantt-dragging-root');
        this.moveDrag(e);
    }

    moveNewTask(drag, p, alt) {
        const d = this.data();
        if (this.state.hourly) {
            const unit = this.timeUnit(d);
            const size = unit || DayMinutes;
            const times = newTimes(this.timeCalendar, drag.day, Math.floor(this.valueAt(p.x, d) / size) * size, unit, alt);
            drag.start = times.start;
            drag.finish = times.finish;
            const left = this.startX(times.start, d);
            drag.ghost.firstChild.setAttribute('x', left);
            drag.ghost.firstChild.setAttribute('width', Math.max(0, this.startX(times.finish, d) - left));
            this.tag(this.rangeText(times.start, times.finish, false), left, this.rowTop(drag.row, d) + (d.rowHeight * (1 - this.barHeight) / 2), false);
            return;
        }

        const day = Math.floor(d.origin + (p.x / d.dayWidth));
        let start = Math.min(drag.day, day);
        let finish = Math.max(drag.day, day);
        if (!alt) {
            start = this.calendar.next(start);
            finish = this.calendar.previous(finish);
            if (finish < start) {
                finish = start;
            }
        }

        drag.start = start;
        drag.finish = finish;
        const rect = drag.ghost.firstChild;
        const left = (start - d.origin) * d.dayWidth;
        rect.setAttribute('x', left);
        rect.setAttribute('width', (finish + 1 - start) * d.dayWidth);
        this.tag(this.rangeText(start, finish, false), left, this.rowTop(drag.row, d) + (d.rowHeight * (1 - this.barHeight) / 2), false);
    }

    endNewTask(drag, e) {
        this.finishDrag();
        const entry = this.entry([drag.ghost], [], { x: e.clientX, y: e.clientY });
        this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitAddTaskAsync', drag.start, drag.finish, Boolean(drag.alt), this.rejections, this.selectionPayload()));
    }

    loadTargets(fixedId, fixedIsPredecessor, replacing) {
        const holder = { value: null };
        this.dotnet.invokeMethodAsync('Unconnectable', fixedId, fixedIsPredecessor, replacing?.[0] ?? null, replacing?.[1] ?? null)
            .then(value => {
                holder.value = value;
                const drag = this.drag ?? this.linking;
                if ((drag?.targets === holder) && drag.point) {
                    this.moveConnect(drag, drag.point);
                }
            })
            .catch(() => { });
        return holder;
    }

    beginConnect(task, end, press, linking) {
        this.setHovered(null);
        const g = this.geometry(task);
        const from = { x: end === 'start' ? g.left - ConnectorGap : g.right + ConnectorGap, y: g.middle };
        this.drag = {
            kind: 'connect',
            fixed: task,
            fixedEnd: end,
            fixedIsPredecessor: true,
            from,
            press,
            linking,
            targets: this.loadTargets(task.id, true, null),
            version: this.data().version,
            target: null
        };
        this.root.classList.add('mussel-gantt-dragging-root');
        this.drawOverlay();
        if (press) {
            this.moveConnect(this.drag, press.start);
        }
    }

    beginReconnect(hit, press) {
        const ends = typeEnds(hit.type);
        const fixedId = hit.moving === 'predecessor' ? hit.successor : hit.predecessor;
        const fixedEnd = hit.moving === 'predecessor' ? ends.to : ends.from;
        const bar = this.barElement(fixedId);
        const path = this.linkPath(hit.predecessor, hit.successor);
        const points = pathPoints(path?.getAttribute('d') ?? '');
        const from = hit.moving === 'predecessor' ? points[points.length - 1] : points[0];
        path?.classList.add('mussel-gantt-reconnecting');
        this.drag = {
            kind: 'reconnect',
            fixed: bar ? this.taskOf(bar) : { id: fixedId, group: false, permissions: Permission.all },
            fixedEnd,
            fixedIsPredecessor: hit.moving === 'successor',
            key: [hit.predecessor, hit.successor],
            type: hit.type,
            path,
            from: from ?? press.start,
            press,
            targets: this.loadTargets(fixedId, hit.moving === 'successor', [hit.predecessor, hit.successor]),
            version: this.data().version,
            target: null
        };
        this.root.classList.add('mussel-gantt-dragging-root');
        this.drawOverlay();
        this.moveConnect(this.drag, press.start);
    }

    connectTarget(drag, p) {
        const bar = this.barsAt(this.rowAt(p.y), p.y)[0];
        if (!bar) {
            return null;
        }

        const task = this.taskOf(bar);
        const g = this.geometry(task);
        if ((p.x < g.left - 4) || (p.x > g.right + 4)) {
            return null;
        }

        const end = p.x < (g.left + g.right) / 2 ? 'start' : 'finish';
        const type = drag.fixedIsPredecessor ? linkType(drag.fixedEnd, end) : linkType(end, drag.fixedEnd);
        const successorIsGroup = drag.fixedIsPredecessor ? task.group : drag.fixed.group;
        let reason = connectReason(drag.targets.value, task.id, type, successorIsGroup, task.permissions, this.texts);
        if ((reason === null) && drag.key && (task.id === (drag.fixedIsPredecessor ? drag.key[1] : drag.key[0])) && (type === drag.type)) {
            reason = '';
        }

        return { task, end, type, g, reason };
    }

    moveConnect(drag, p) {
        drag.point = p;
        const target = this.connectTarget(drag, p);
        drag.target = target;
        const temp = this.layers.temp;
        temp.replaceChildren();
        this.layers.targets.replaceChildren();
        const end = target ? { x: target.end === 'start' ? target.g.left : target.g.right, y: target.g.middle } : p;
        const line = svg('path', 'mussel-gantt-link-temp');
        line.setAttribute('d', `M${drag.from.x} ${drag.from.y}L${end.x} ${end.y}`);
        temp.append(line);
        if (target) {
            const half = svg('rect', target.reason === null ? 'mussel-gantt-target' : 'mussel-gantt-target mussel-gantt-target-bad');
            const middle = (target.g.left + target.g.right) / 2;
            half.setAttribute('x', target.end === 'start' ? target.g.left : middle);
            half.setAttribute('y', target.g.top);
            half.setAttribute('width', Math.max(1, (target.g.right - target.g.left) / 2));
            half.setAttribute('height', Math.max(1, target.g.bottom - target.g.top));
            this.layers.targets.append(half);
        }

        const fixedName = this.taskName(drag.fixed.id);
        const targetName = target ? this.taskName(target.task.id) : '';
        const typeName = target ? LinkTypeNames[target.type] : '';
        const names = drag.fixedIsPredecessor ? [fixedName, targetName] : [targetName, fixedName];
        const text = target?.reason ? target.reason : target ? `${names[0]} → ${names[1]} (${typeName})` : fixedName;
        this.tag(text, p.x + 12, p.y + 12, Boolean(target?.reason), 0, drag);
    }

    taskName(id) {
        const row = this.rowElement(id);
        const name = row?.querySelector('.mussel-gantt-name .mussel-gantt-text')?.textContent ?? '';
        const number = row?.querySelector('.mussel-gantt-number')?.textContent ?? '';
        return `${number} ${name}`.trim();
    }

    endConnect(drag, e) {
        const target = drag.target;
        this.finishDrag();
        drag.path?.classList.remove('mussel-gantt-reconnecting');
        if (!target) {
            return;
        }

        if (target.reason) {
            this.showReason(target.reason, { x: e.clientX, y: e.clientY });
            return;
        }

        if (target.reason === '') {
            return;
        }

        const temp = svg('path', 'mussel-gantt-link-temp mussel-gantt-ghost');
        temp.setAttribute('d', `M${drag.from.x} ${drag.from.y}L${target.end === 'start' ? target.g.left : target.g.right} ${target.g.middle}`);
        this.layers.ghosts.append(temp);
        const hidden = drag.path ? [drag.path] : [];
        const entry = this.entry([temp], hidden, { x: e.clientX, y: e.clientY });
        if (drag.kind === 'connect') {
            this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitConnectAsync', drag.fixed.id, target.task.id, target.type, drag.version, this.rejections, this.selectionPayload()));
            return;
        }

        this.commit(entry, () => this.dotnet.invokeMethodAsync(
            'CommitReconnectAsync', drag.key[0], drag.key[1], !drag.fixedIsPredecessor, target.task.id, target.type, drag.version, this.rejections, this.selectionPayload()));
    }

    reorderPress(cell, e, touch) {
        if (!this.movable || !this.selection.rows || !cell.classList.contains('mussel-gantt-number') || e.shiftKey || e.ctrlKey || e.metaKey || !this.editable() || this.isEditing()) {
            return false;
        }

        const row = cell.closest('.mussel-gantt-row');
        const id = row?.dataset.id;
        const index = Number(row?.getAttribute('aria-rowindex')) - 2;
        if (!id || !this.isSelected(id, index)) {
            return false;
        }

        this.focus();
        this.startPress(e, touch, { kind: 'row', id, row: index }, true);
        return true;
    }

    beginReorder(press, e) {
        this.setHovered(null);
        try {
            this.scroller.setPointerCapture(press.pointerId);
        } catch {
        }

        this.drag = { kind: 'row', press, version: press.version, targets: this.loadReorder(), line: null, boundary: null, reason: null };
        this.root.classList.add('mussel-gantt-dragging-root', 'mussel-gantt-reordering');
        this.moveDrag(e);
    }

    loadReorder() {
        const holder = { value: null };
        this.dotnet.invokeMethodAsync('ReorderTargets', this.selectionPayload())
            .then(value => {
                holder.value = value;
                if ((this.drag?.targets === holder) && this.pointer) {
                    this.moveDrag({ clientX: this.pointer.x, clientY: this.pointer.y, altKey: this.pointer.alt });
                }
            })
            .catch(() => { });
        return holder;
    }

    tableRow(index) {
        return this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[aria-rowindex="${index + 2}"]`);
    }

    reorderAt(clientY) {
        const table = this.part('table');
        if (!table) {
            return null;
        }

        const d = this.data();
        const rect = table.getBoundingClientRect();
        const view = this.scroller.getBoundingClientRect();
        const total = this.tableRow(0)?.classList.contains('mussel-gantt-total') ? 1 : 0;
        const first = Math.max(total, Math.ceil((view.top + (d.rowHeight * 2) - rect.top) / d.rowHeight));
        const last = Math.min(this.lastTaskRow() + 1, Math.floor((view.top + this.scroller.clientHeight - rect.top) / d.rowHeight));
        if (last < first) {
            return null;
        }

        const k = reorderBoundary(clientY - rect.top, d.rowHeight, first, last);
        const row = k - 1 >= total ? this.tableRow(k - 1) : null;
        if ((k - 1 >= total) && !row?.dataset.id) {
            return null;
        }

        return {
            k,
            above: row ? k - 1 : -1,
            aboveId: row?.dataset.id ?? null,
            level: row ? reorderLevel(Number(row.getAttribute('aria-level')), row.getAttribute('aria-expanded') === 'true') : 0
        };
    }

    moveReorder(drag, e) {
        const boundary = this.reorderAt(e.clientY);
        drag.boundary = boundary;
        if (!boundary) {
            drag.line?.remove();
            drag.line = null;
            drag.tag?.remove();
            drag.tag = null;
            drag.reason = null;
            return;
        }

        const targets = drag.targets.value;
        drag.reason = targets?.reason ?? runAt(targets?.refused, boundary.above)?.reason ?? null;
        if (!drag.line) {
            drag.line = html('div', 'mussel-gantt-reorder-line');
            drag.line.append(html('span', 'mussel-gantt-reorder-count'));
            this.float().append(drag.line);
        }

        const count = targets?.count ?? 0;
        drag.line.firstChild.textContent = count >= 2 ? String(count) : '';
        drag.line.firstChild.hidden = count < 2;
        drag.line.classList.toggle('mussel-gantt-reorder-bad', Boolean(drag.reason));
        drag.line.reorder = boundary;
        this.placeReorder(drag.line);
        if (drag.reason) {
            this.clientTag(drag.reason, e.clientX + 12, e.clientY + 12, true);
        } else {
            drag.tag?.remove();
            drag.tag = null;
        }
    }

    placeReorder(line) {
        const table = this.part('table');
        if (!table || !line.reorder) {
            return;
        }

        const rect = table.getBoundingClientRect();
        const right = rect.left + table.clientWidth;
        const name = table.querySelector('.mussel-gantt-row .mussel-gantt-name');
        const start = name ? name.getBoundingClientRect().left + 4 + (line.reorder.level * 16) : rect.left;
        const left = Math.max(rect.left, Math.min(right - 16, start));
        line.style.left = `${Math.round(left)}px`;
        line.style.top = `${Math.round(rect.top + (line.reorder.k * this.data().rowHeight))}px`;
        line.style.width = `${Math.max(0, Math.round(right - left))}px`;
    }

    fillable() {
        const s = this.selection;
        return this.state.fill && this.editable() && (this.editState === 'ready') && Boolean(s.active) && !s.rows && !this.linking;
    }

    placeFill() {
        const b = this.fillable() ? this.rangeBounds() : null;
        const cell = b ? this.cellAt(b.bottom, b.columns[b.right]) : null;
        const table = this.part('table');
        const rect = cell?.getBoundingClientRect();
        const view = this.scroller.getBoundingClientRect();
        const top = this.part('corner')?.getBoundingClientRect().bottom ?? view.top;
        const area = table?.getBoundingClientRect();
        const shown = rect && area && (rect.bottom > top) && (rect.bottom <= view.top + this.scroller.clientHeight) && (rect.right > area.left) && (rect.right <= Math.min(area.right, view.left + this.scroller.clientWidth) + 1);
        if (!shown) {
            if (this.fillHandle) {
                this.fillHandle.hidden = true;
            }

            return;
        }

        if (!this.fillHandle) {
            const handle = html('div', 'mussel-gantt-fill-handle');
            handle.setAttribute('aria-hidden', 'true');
            handle.addEventListener('pointerdown', e => this.beginFill(e));
            this.float().append(handle);
            this.fillHandle = handle;
        }

        this.fillHandle.hidden = false;
        this.fillHandle.classList.toggle('mussel-gantt-fill-touch', this.pointerType === 'touch');
        this.fillHandle.style.left = `${Math.round(rect.right - 4)}px`;
        this.fillHandle.style.top = `${Math.round(rect.bottom - 4)}px`;
    }

    beginFill(e) {
        e.preventDefault();
        e.stopPropagation();
        const source = this.rangeBounds();
        if (!source || !this.fillable() || this.drag || ((e.pointerType === 'mouse') && (e.button !== 0))) {
            return;
        }

        this.pointerType = e.pointerType || 'mouse';
        this.focus();
        this.hideReason();
        const touch = this.pointerType !== 'mouse';
        this.startPress(e, touch, { kind: 'fill' }, true);
        clearTimeout(this.press.timer);
        this.press.armed = true;
        this.press.moved = true;
        this.drag = { kind: 'fill', press: this.press, source, touch, target: null, frame: null, keep: false };
        this.root.classList.add('mussel-gantt-dragging-root');
    }

    moveFill(drag, e) {
        const table = this.part('table');
        if (!table) {
            return;
        }

        const d = this.data();
        const row = rowAtUnit(d.tops, (e.clientY - table.getBoundingClientRect().top) / d.rowHeight);
        const last = this.lastTaskRow();
        drag.target = fillTarget(drag.source, row, this.state.total ? 1 : 0, this.state.adds ? last + MaxFillRows : last);
        this.placeFillFrame(drag);
    }

    placeFillFrame(drag) {
        const table = this.part('table');
        const target = drag.target;
        const d = this.data();
        if (this.state.adds) {
            const visible = Math.ceil(this.scroller.clientHeight / d.rowHeight);
            const extra = Math.max(0, (target?.bottom ?? 0) + 1 - d.rows);
            const room = Math.min(extra + visible, this.lastTaskRow() + MaxFillRows + 1 - d.rows);
            this.scroller.style.setProperty('--mussel-gantt-fill-space', `${Math.max(0, room) * d.rowHeight}px`);
        }

        if (!target || !table) {
            drag.frame?.remove();
            drag.frame = null;
            return;
        }

        if (!drag.frame) {
            drag.frame = html('div', 'mussel-gantt-fill-range');
            drag.frame.append(html('div', 'mussel-gantt-fill-rows'));
            this.float().append(drag.frame);
        }

        const columns = drag.source.columns;
        const head = col => this.root.querySelector(`.mussel-gantt-corner .mussel-gantt-colhead[data-col="${CSS.escape(col)}"]`)?.getBoundingClientRect();
        const first = head(columns[drag.source.left]);
        const end = head(columns[drag.source.right]);
        const area = table.getBoundingClientRect();
        const view = this.scroller.getBoundingClientRect();
        const left = first?.left ?? area.left;
        const right = end?.right ?? area.right;
        const top = area.top + this.rowTop(target.top, d);
        const height = this.rowBottom(target.bottom, d) - this.rowTop(target.top, d);
        const clipTop = Math.max(0, (this.part('corner')?.getBoundingClientRect().bottom ?? view.top) - top);
        const clipBottom = Math.max(0, top + height - (view.top + this.scroller.clientHeight));
        const clipLeft = Math.max(0, area.left - left);
        const clipRight = Math.max(0, right - Math.min(area.right, view.left + this.scroller.clientWidth));
        const style = drag.frame.style;
        style.left = `${Math.round(left)}px`;
        style.top = `${Math.round(top)}px`;
        style.width = `${Math.round(right - left)}px`;
        style.height = `${Math.round(height)}px`;
        style.clipPath = `inset(${Math.round(clipTop)}px ${Math.round(clipRight)}px ${Math.round(clipBottom)}px ${Math.round(clipLeft)}px)`;
        const rows = drag.frame.firstChild;
        const from = Math.max(target.top, d.rows);
        rows.hidden = target.bottom < from;
        rows.style.top = `${this.rowTop(from, d) - this.rowTop(target.top, d)}px`;
        rows.style.height = `${Math.max(0, target.bottom + 1 - from) * d.rowHeight}px`;
        rows.style.backgroundSize = `100% ${d.rowHeight}px`;
    }

    endFill(drag, e) {
        const target = drag.target;
        drag.keep = Boolean(target);
        this.finishDrag();
        this.placeFill();
        if (!target) {
            return;
        }

        const s = drag.source;
        const entry = this.entry([], [], { x: e.clientX, y: e.clientY });
        entry.sticky = true;
        entry.space = true;
        entry.rendered = () => this.selectFilled(s, target);
        this.commit(entry, () => this.dotnet.invokeMethodAsync('FillAsync', s.top, s.bottom, s.columns[s.left], s.columns[s.right], target.down ? target.bottom : target.top, !drag.touch && (e.ctrlKey || e.altKey), drag.press.rowStamp, this.rejections, this.selectionPayload()));
    }

    selectFilled(source, target) {
        const s = this.selection;
        if (s.rows || !s.active) {
            return;
        }

        this.setSelection({ ...s, tasks: new Set(s.tasks), excluded: new Set(s.excluded), links: new Set(s.links), from: Math.min(source.top, target.top), to: Math.max(source.bottom, target.bottom), anchor: s.anchor ?? s.active });
    }

    clearFillSpace() {
        this.scroller.style.removeProperty('--mussel-gantt-fill-space');
    }

    placeReorders() {
        if ((this.drag?.kind === 'row') && this.pointer) {
            this.moveReorder(this.drag, { clientX: this.pointer.x, clientY: this.pointer.y });
        }

        for (const entry of this.pending) {
            for (const ghost of entry.ghosts) {
                if (ghost.reorder) {
                    this.placeReorder(ghost);
                }
            }
        }
    }

    endReorder(drag, e) {
        const { boundary, reason, line } = drag;
        drag.line = null;
        this.finishDrag();
        const point = { x: e.clientX, y: e.clientY };
        if (!boundary || reason) {
            line?.remove();
            this.showReason(reason, point);
            return;
        }

        const entry = this.entry(line ? [line] : [], [], point);
        this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitReorderAsync', boundary.aboveId, drag.version, this.rejections, this.selectionPayload()));
    }

    startLinking(task, end, p) {
        this.beginConnect(task, end, null, true);
        this.linking = this.drag;
        this.drag = null;
        this.root.classList.remove('mussel-gantt-dragging-root');
        this.root.classList.add('mussel-gantt-linking');
        this.moveConnect(this.linking, p);
    }

    moveLinking(e) {
        if (!this.part('body')) {
            return;
        }

        this.moveConnect(this.linking, this.point(e));
    }

    linkingClick(p, e, touch) {
        const linking = this.linking;
        const target = this.connectTarget(linking, p);
        if (!target) {
            this.cancelLinking();
            return;
        }

        linking.target = target;
        this.linking = null;
        this.root.classList.remove('mussel-gantt-linking');
        this.drag = linking;
        this.endConnect(linking, e);
        if (touch) {
            this.drawOverlay();
        }
    }

    cancelLinking() {
        if (!this.linking) {
            return false;
        }

        this.linking.tag?.remove();
        this.linking = null;
        this.root.classList.remove('mussel-gantt-linking');
        this.layers?.temp?.replaceChildren();
        this.layers?.targets?.replaceChildren();
        this.drawOverlay();
        return true;
    }

    edge(e, vertical, horizontal = true) {
        const press = this.press;
        if (press?.touch && !press.moved) {
            return;
        }

        const drag = this.drag;
        const area = this.timelineArea();
        const threshold = press?.touch ? TouchSlop : DragThreshold;
        if (!drag.aims) {
            drag.aims = edgeAims();
            if (press) {
                aimEdges(drag.aims, press.client.x, press.client.y, area, horizontal, vertical, threshold);
            }
        }

        const step = aimEdges(drag.aims, e.clientX, e.clientY, area, horizontal, vertical, threshold);
        if (!step) {
            this.stopEdge();
            return;
        }

        this.edgeStep = step;
        if (!this.edgeFrame) {
            const tick = () => {
                if (!this.drag || !this.edgeStep) {
                    this.edgeFrame = 0;
                    return;
                }

                this.scroller.scrollLeft += this.edgeStep.dx;
                this.scroller.scrollTop += this.edgeStep.dy;
                if (this.pointer) {
                    this.moveDrag({ clientX: this.pointer.x, clientY: this.pointer.y, altKey: this.pointer.alt });
                }

                this.edgeFrame = requestAnimationFrame(tick);
            };
            this.edgeFrame = requestAnimationFrame(tick);
        }
    }

    followScroll() {
        const p = this.pointer;
        if (!p || (!this.drag && !this.linking)) {
            return;
        }

        const e = { clientX: p.x, clientY: p.y, altKey: p.alt };
        if (this.drag) {
            this.moveDrag(e);
        } else {
            this.moveLinking(e);
        }
    }

    stopEdge() {
        this.edgeStep = null;
        cancelAnimationFrame(this.edgeFrame);
        this.edgeFrame = 0;
    }

    accepts() {
        return Boolean(this.state.drops) && this.editable() && !this.drag && !this.press && !this.linking && !this.pinch && (this.editState !== 'committing') && Boolean(this.part('body'));
    }

    enterExternal(carry) {
        this.setHovered(null);
        this.setCursor('');
        this.external = { carry, x: 0, y: 0, alt: false, aims: edgeAims(), target: null, shadow: null, line: null, tag: null, rows: null, step: null, frame: 0 };
        this.root.classList.add('mussel-gantt-receiving');
    }

    moveExternal(x, y, alt) {
        const ex = this.external;
        ex.x = x;
        ex.y = y;
        ex.alt = alt;
        this.updateExternal();
        ex.step = this.externalStep(ex);
        if (!ex.step) {
            cancelAnimationFrame(ex.frame);
            ex.frame = 0;
        } else if (!ex.frame) {
            const tick = () => {
                if ((this.external !== ex) || !ex.step) {
                    ex.frame = 0;
                    return;
                }

                this.scroller.scrollLeft += ex.step.dx;
                this.scroller.scrollTop += ex.step.dy;
                this.updateExternal();
                ex.frame = requestAnimationFrame(tick);
            };
            ex.frame = requestAnimationFrame(tick);
        }

        return Boolean(ex.target) && !ex.target.reason;
    }

    timelineArea(d = this.data()) {
        const rect = this.scroller.getBoundingClientRect();
        return {
            left: rect.left + this.tableWidth(),
            right: rect.left + this.scroller.clientWidth,
            top: rect.top + (d.rowHeight * 2),
            bottom: rect.top + this.scroller.clientHeight,
            head: rect.top
        };
    }

    externalStep(ex) {
        const area = this.timelineArea();
        const inside = (ex.x >= area.left) && (ex.x < area.right) && (ex.y >= area.head) && (ex.y < area.bottom);
        return aimEdges(ex.aims, ex.x, ex.y, area, inside, inside, ex.carry.touch ? TouchSlop : DragThreshold);
    }

    externalRows(ex, stamp) {
        if (ex.rows?.stamp !== stamp) {
            const holder = { stamp, value: null };
            ex.rows = holder;
            this.call('ExternalRows', stamp).then(value => {
                holder.value = { refused: value?.refused ?? [], calendars: value?.calendars ?? [], definitions: (value?.definitions ?? []).map(calendarPair) };
                if ((this.external === ex) && (ex.rows === holder)) {
                    this.updateExternal();
                }
            });
        }

        return ex.rows.value;
    }

    externalTarget(ex) {
        const body = this.part('body');
        if (!body || !this.layers?.ghosts) {
            return null;
        }

        const d = this.data();
        const area = this.timelineArea(d);
        if ((ex.x < area.left) || (ex.x >= area.right) || (ex.y < area.top) || (ex.y >= area.bottom)) {
            return null;
        }

        const rect = body.getBoundingClientRect();
        const p = { x: ex.x - rect.left, y: ex.y - rect.top };
        const row = this.rowAt(p.y);
        const total = this.state.total ? 1 : 0;
        if ((row < total) || (row >= d.rows)) {
            return null;
        }

        const rows = this.externalRows(ex, d.rowStamp);
        const size = this.state.hourly ? (this.timeUnit(d) || DayMinutes) : 1;
        const value = Math.floor(this.valueAt(p.x, d) / size) * size;
        if (this.state.byResource) {
            const units = unitTop(d.tops, row + 1) - unitTop(d.tops, row);
            const lane = Math.max(0, Math.min(units - 1, Math.floor((p.y - this.rowTop(row, d)) / d.rowHeight)));
            const index = rows?.calendars[row] ?? -1;
            return { row, value, stamp: d.rowStamp, reason: runAt(rows?.refused, row)?.reason ?? null, pair: index >= 0 ? rows.definitions[index] : null, boundary: null, top: this.rowTop(row, d) + (lane * d.rowHeight) };
        }

        const first = Math.max(total, Math.ceil((area.top - rect.top) / d.rowHeight));
        const last = Math.min(d.rows - (this.state.adds ? 1 : 0), Math.floor((area.bottom - rect.top) / d.rowHeight));
        if (last < first) {
            return null;
        }

        const k = reorderBoundary(p.y, d.rowHeight, first, last);
        const above = k - 1 >= total ? k - 1 : -1;
        const element = above >= 0 ? this.tableRow(above) : null;
        const level = element ? reorderLevel(Number(element.getAttribute('aria-level')), element.getAttribute('aria-expanded') === 'true') : 0;
        const reason = above >= 0 ? (runAt(rows?.refused, above)?.reason ?? null) : null;
        return { row: above, value, stamp: d.rowStamp, reason, pair: null, boundary: { k, level }, top: Math.max(0, this.rowTop(k, d) - (d.rowHeight / 2)) };
    }

    updateExternal() {
        const ex = this.external;
        if (!ex) {
            return;
        }

        const target = this.externalTarget(ex);
        ex.target = target;
        this.root.classList.toggle('mussel-gantt-placing', Boolean(target) && !target.reason);
        if (target && !target.reason) {
            this.shapeExternal(ex, target);
        } else {
            ex.shadow?.remove();
            ex.shadow = null;
            if (target) {
                this.clientTag(target.reason, ex.x + 12, ex.y + 12, true, 0, ex);
            } else {
                ex.tag?.remove();
                ex.tag = null;
            }
        }

        if (target?.boundary && this.part('table')) {
            if (!ex.line) {
                ex.line = html('div', 'mussel-gantt-reorder-line');
                this.float().append(ex.line);
            }

            ex.line.classList.toggle('mussel-gantt-reorder-bad', Boolean(target.reason));
            ex.line.reorder = target.boundary;
            this.placeReorder(ex.line);
        } else {
            ex.line?.remove();
            ex.line = null;
        }
    }

    shapeExternal(ex, target) {
        const d = this.data();
        const hourly = this.state.hourly;
        const carry = ex.carry;
        const pair = target.pair ?? { day: this.calendar, time: this.timeCalendar };
        const { amount, unit } = dropAmount(carry.duration, carry.unit, hourly, this.state.durationUnit ?? 0);
        const range = dropRange(pair, hourly, target.value, amount, unit, ex.alt);
        let start = range.start;
        let finish = range.finish;
        if (!hourly) {
            start = range.milestone ? endDayOf(range.start) : Math.floor(range.start / DayMinutes);
            finish = range.milestone ? start : Math.max(start, endDayOf(range.finish));
        }

        let shadow = ex.shadow;
        if (!shadow?.isConnected || (shadow.milestone !== range.milestone)) {
            shadow?.remove();
            shadow = svg('g', range.milestone ? 'mussel-gantt-task mussel-gantt-milestone mussel-gantt-ghost' : 'mussel-gantt-task mussel-gantt-ghost');
            shadow.milestone = range.milestone;
            if (carry.color) {
                shadow.style.setProperty('--mussel-gantt-c', carry.color);
            }

            shadow.append(svg('rect', range.milestone ? 'mussel-gantt-diamond' : 'mussel-gantt-rest'));
            if (carry.name) {
                const label = svg('text', 'mussel-gantt-label');
                label.textContent = carry.name;
                shadow.append(label);
            }

            this.layers.ghosts.append(shadow);
            ex.shadow = shadow;
        }

        shadow.setAttribute('transform', `translate(0,${target.top})`);
        const left = this.startX(start, d);
        const shape = shadow.firstChild;
        let right;
        if (range.milestone) {
            const center = left + (hourly ? 0 : d.dayWidth / 2);
            shape.setAttribute('transform', `translate(${center},${d.rowHeight / 2}) rotate(45)`);
            right = center + (d.rowHeight * this.barHeight / 2);
        } else {
            right = this.finishX(finish, d);
            shape.setAttribute('x', left);
            shape.setAttribute('width', Math.max(0, right - left));
        }

        const label = shadow.querySelector('.mussel-gantt-label');
        label?.setAttribute('x', right + 6);
        label?.setAttribute('y', d.rowHeight / 2);
        const text = this.rangeText(start, finish, range.milestone, { calendars: pair }, 'move', ex.alt, hourly ? null : [range.start, range.finish]);
        this.tag(text, left, target.top + (d.rowHeight * (1 - this.barHeight) / 2), false, 0, ex);
    }

    leaveExternal() {
        const ex = this.external;
        if (!ex) {
            return;
        }

        this.external = null;
        cancelAnimationFrame(ex.frame);
        ex.shadow?.remove();
        ex.line?.remove();
        ex.tag?.remove();
        this.root.classList.remove('mussel-gantt-receiving', 'mussel-gantt-placing');
    }

    loseExternal() {
        const carry = this.external?.carry;
        this.leaveExternal();
        carry?.source.lost(this);
    }

    refreshExternal() {
        if (!this.external) {
            return;
        }

        if (this.accepts()) {
            this.updateExternal();
        } else {
            this.loseExternal();
        }
    }

    dropExternal() {
        const ex = this.external;
        if (!ex) {
            return false;
        }

        this.updateExternal();
        const { target, shadow, line, carry } = ex;
        ex.shadow = null;
        ex.line = null;
        this.leaveExternal();
        const point = { x: ex.x, y: ex.y };
        if (!target || target.reason) {
            shadow?.remove();
            line?.remove();
            this.showReason(target?.reason, point);
            return false;
        }

        if (this.isEditing()) {
            this.commitEdit(null, true);
        }

        this.focus();
        const entry = this.entry(line ? [shadow, line] : [shadow], [], point);
        this.commit(entry, () => this.dotnet.invokeMethodAsync('CommitDropAsync', carry.value, carry.name, carry.color, carry.duration, carry.unit, target.value, ex.alt, target.row, target.stamp, this.rejections, this.selectionPayload()));
        return true;
    }

    entry(ghosts, hidden, point) {
        return { ghosts, hidden, point, version: null };
    }

    commit(entry, call) {
        this.pending.push(entry);
        if (this.state.wait) {
            this.waiting = true;
            for (const ghost of entry.ghosts) {
                ghost.setAttribute('data-pending', '');
            }
        }

        const run = this.commits.then(() => this.send(entry, call));
        this.commits = run;
        this.track(run);
    }

    async send(entry, call) {
        if (!this.pending.includes(entry)) {
            return;
        }

        let result = null;
        this.sending = entry;
        try {
            result = await this.answered(call());
        } catch {
            result = null;
            this.rejections = AllRejections;
        }

        this.sending = null;
        this.waiting = false;
        for (const ghost of entry.ghosts) {
            ghost.removeAttribute('data-pending');
        }

        if (result) {
            this.rejections = result.rejections;
        }

        if (result?.accepted) {
            entry.version = result.version;
            entry.accepted?.(result);
            this.settlePending();
            this.announce(result.reason ?? result.notice);
            if (result.reason) {
                this.showReason(result.reason, entry.point, entry.sticky);
            }

            return;
        }

        this.revertFrom(entry);
        if (result?.reason) {
            this.announce(result.reason);
            this.showReason(result.reason, entry.point, entry.sticky);
        }
    }

    cleanEntry(entry) {
        if (entry.space && (this.drag?.kind !== 'fill')) {
            this.clearFillSpace();
        }

        for (const ghost of entry.ghosts) {
            ghost.remove();
        }

        for (const element of entry.hidden) {
            element.classList.remove('mussel-gantt-dragging');
        }
    }

    settlePending() {
        const rendered = this.data().version;
        const kept = [];
        for (const entry of this.pending) {
            if ((entry.version === null) || (rendered < entry.version)) {
                kept.push(entry);
            } else {
                this.cleanEntry(entry);
                entry.rendered?.();
            }
        }

        this.pending = kept;
        for (const entry of kept) {
            for (const element of entry.hidden) {
                if (element.isConnected) {
                    element.classList.add('mussel-gantt-dragging');
                }
            }
        }
    }

    revertFrom(entry) {
        const index = this.pending.indexOf(entry);
        if (index < 0) {
            return;
        }

        for (const item of this.pending.splice(index)) {
            this.cleanEntry(item);
        }

        this.settlePending();
    }

    showPreview(lines) {
        this.hideReason();
        if (!this.preview) {
            this.cancelDrag();
            this.cancelLinking();
            this.loseExternal();
            this.closeMenu();
            if (this.isEditing()) {
                this.finishEdit();
            }

            const band = html('div', 'mussel-gantt-preview');
            band.setAttribute('role', 'group');
            const text = html('div', 'mussel-gantt-preview-text');
            const buttons = html('div', 'mussel-gantt-preview-buttons');
            const confirm = html('button', 'mussel-gantt-preview-confirm', this.texts.confirmText ?? '');
            const cancel = html('button', 'mussel-gantt-preview-cancel', this.texts.cancelText ?? '');
            for (const button of [confirm, cancel]) {
                button.type = 'button';
            }

            confirm.addEventListener('click', () => this.answerPreview(true));
            cancel.addEventListener('click', () => this.answerPreview(false));
            buttons.append(confirm, cancel);
            band.append(text, buttons);
            this.float().append(band);
            if (this.dialog) {
                this.dialog.element.hidden = true;
            }

            this.preview = { band, text, buttons: [confirm, cancel], answered: false, point: this.sending?.point ?? this.reasonPoint() };
            this.root.classList.add('mussel-gantt-previewing');
            confirm.focus();
        }

        const preview = this.preview;
        preview.text.replaceChildren(...lines.map(line => html('div', null, line)));
        this.placePreview(preview);
        this.announce(lines.join(' '));
    }

    placePreview(preview) {
        const rect = this.root.getBoundingClientRect();
        const width = preview.band.offsetWidth;
        const height = preview.band.offsetHeight;
        const x = Math.max(rect.left, Math.min(preview.point.x, rect.right - width));
        const below = preview.point.y + PreviewGap;
        const y = below + height <= rect.bottom ? below : Math.max(rect.top, preview.point.y - PreviewGap - height);
        preview.band.style.left = `${Math.round(x)}px`;
        preview.band.style.top = `${Math.round(y)}px`;
    }

    previewKey(e) {
        const name = keyName(e, this.mac);
        const buttons = this.preview.buttons;
        const focused = buttons.indexOf(document.activeElement);
        if ((name === 'Enter') || (name === 'Space')) {
            e.preventDefault();
            if (focused >= 0) {
                buttons[focused].click();
            } else if (name === 'Enter') {
                this.answerPreview(true);
            }

            return;
        }

        if (name === 'Escape') {
            e.preventDefault();
            this.answerPreview(false);
            return;
        }

        if ((name === 'Tab') || (name === 'Shift+Tab')) {
            e.preventDefault();
            const step = name === 'Tab' ? 1 : buttons.length - 1;
            buttons[(Math.max(focused, 0) + step) % buttons.length].focus();
            return;
        }

        const command = name ? this.commandMap.get(commandKey(name)) : null;
        if (command?.local) {
            e.preventDefault();
            this.runCommand(command, null, true);
            return;
        }

        if (name) {
            e.preventDefault();
        }
    }

    answerPreview(confirmed) {
        const preview = this.preview;
        if (!preview || preview.answered) {
            return;
        }

        preview.answered = true;
        for (const button of preview.buttons) {
            button.disabled = true;
        }

        this.dotnet.invokeMethodAsync('AnswerPreview', confirmed).catch(() => { });
    }

    hidePreview() {
        const preview = this.preview;
        if (!preview) {
            return;
        }

        this.preview = null;
        preview.band.remove();
        this.root.classList.remove('mussel-gantt-previewing');
        const waits = [...this.previewWaits];
        this.previewWaits.clear();
        for (const arm of waits) {
            arm();
        }

        if (this.dialog) {
            this.dialog.element.hidden = false;
            this.dialog.element.querySelector('select, input, button')?.focus();
        } else {
            this.focus();
        }
    }

    showReason(text, point, sticky) {
        this.hideReason();
        if (!text) {
            return;
        }

        const reason = html('div', 'mussel-gantt-reason', text);
        const at = point ?? this.reasonPoint();
        reason.style.left = `${Math.round(at.x)}px`;
        reason.style.top = `${Math.round(at.y)}px`;
        this.float().append(reason);
        this.reason = { element: reason, timer: sticky ? 0 : setTimeout(() => this.hideReason(), ReasonDuration) };
    }

    reasonPoint() {
        const cell = this.root.querySelector('.mussel-gantt-active') ?? this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-task.${Selected}`);
        if (cell) {
            const rect = cell.getBoundingClientRect();
            return { x: rect.left, y: rect.bottom + 4 };
        }

        const rect = this.root.getBoundingClientRect();
        return { x: rect.left + (rect.width / 2), y: rect.top + (rect.height / 2) };
    }

    hideReason() {
        if (!this.reason) {
            return;
        }

        clearTimeout(this.reason.timer);
        this.reason.element.remove();
        this.reason = null;
    }

    click(e) {
        if (this.preview || (this.editState === 'committing')) {
            return;
        }

        const toggle = e.target.closest('[data-toggle]');
        if (toggle) {
            e.preventDefault();
            this.call('ToggleAsync', toggle.dataset.toggle);
            return;
        }

        const resource = e.target.closest('[data-toggle-resource]');
        if (resource) {
            e.preventDefault();
            this.call('ToggleResourceAsync', resource.dataset.toggleResource);
            return;
        }

        const row = e.target.closest('.mussel-gantt-table .mussel-gantt-row');
        if (row && this.state.clicks && (e.detail <= 1)) {
            this.call('PointerAsync', false, ElementKind.row, row.dataset.id ?? null, null, null, null, e.shiftKey, e.ctrlKey, e.altKey, e.metaKey);
        }
    }

    doubleClick(e) {
        const target = document.elementFromPoint(e.clientX, e.clientY) ?? e.target;
        if (this.preview || !this.root.contains(target) || target.closest('.mussel-gantt-float')) {
            return;
        }

        const row = target.closest('.mussel-gantt-table .mussel-gantt-row');
        if (row) {
            if (this.state.clicks) {
                this.call('PointerAsync', true, ElementKind.row, row.dataset.id ?? null, null, null, null, e.shiftKey, e.ctrlKey, e.altKey, e.metaKey);
            }

            const cell = target.closest('.mussel-gantt-cell');
            if (cell && (cell === this.activeCell()) && (this.editState === 'ready')) {
                this.beginEdit();
            }

            return;
        }

        if (!target.closest('.mussel-gantt-body')) {
            return;
        }

        const p = this.point(e);
        const hit = this.hitTest(p, this.pointerType === 'touch');
        if (hit.kind === 'bar') {
            this.pointerEvent(true, ElementKind.bar, hit.task.id, null, null, p, e);
            this.runCommand(this.command('TaskInformation'), null, true);
            return;
        }

        if ((hit.kind === 'link') || (hit.kind === 'reconnect')) {
            this.pointerEvent(true, ElementKind.dependency, null, hit.predecessor, hit.successor, p, e);
            this.selectLink(hit.predecessor, hit.successor, null);
            this.runCommand(this.command('EditDependency'), null, true);
            return;
        }

        this.pointerEvent(true, hit.kind === 'empty' ? ElementKind.row : ElementKind.background, null, null, null, p, e);
    }

    focusOut(e) {
        if (e.relatedTarget && this.root.contains(e.relatedTarget)) {
            return;
        }

        this.cancelDrag();
        this.cancelLinking();
        if (e.relatedTarget && this.isEditing()) {
            this.commitEdit(null, true);
        }
    }

    keyDown(e) {
        if (this.preview) {
            this.previewKey(e);
            return;
        }

        if (this.dialog?.element.contains(e.target)) {
            return;
        }

        if (this.menu) {
            if (this.menuKey(e)) {
                e.preventDefault();
            }

            return;
        }

        if (this.drag || this.press?.moved) {
            if (e.key === 'Escape') {
                e.preventDefault();
                this.cancelDrag();
            } else if (!['Shift', 'Control', 'Alt', 'Meta'].includes(e.key)) {
                e.preventDefault();
            }

            return;
        }

        if (!['Shift', 'Control', 'Alt', 'Meta'].includes(e.key)) {
            this.hideReason();
        }

        if (e.isComposing || (e.keyCode === 229)) {
            this.closeMenu();
            return;
        }

        if ((e.key === 'Enter') && (performance.now() - this.compositionEndAt < 50)) {
            e.preventDefault();
            return;
        }

        if (this.editState === 'committing') {
            this.queueKey(e);
            return;
        }

        const typing = (e.target !== this.sink) && e.target?.closest?.(InputSelector) && (e.target !== this.root);
        if (typing) {
            return;
        }

        const name = keyName(e, this.mac);
        if (!name) {
            return;
        }

        if (this.isEditing()) {
            if (this.popupKey(e, name) || this.editingKey(e, name)) {
                e.preventDefault();
            }

            return;
        }

        if (name === 'Escape') {
            if (this.cancelLinking() || this.collapseSelection()) {
                e.preventDefault();
            }

            this.hideReason();
            return;
        }

        if ((name === 'ContextMenu') || (name === 'Shift+F10')) {
            e.preventDefault();
            this.keyMenu();
            return;
        }

        if (name === 'Shift+Space') {
            const active = this.selection.active;
            if (active?.id) {
                e.preventDefault();
                this.selectTask(active.id, active.row, {}, true);
            }

            return;
        }

        if ((name === 'Delete') && !this.selection.rows && (this.selection.links.size === 0)) {
            e.preventDefault();
            this.clearCells();
            return;
        }

        if (((name === 'Ctrl+C') || (name === 'Ctrl+X')) && !this.selection.rows) {
            return;
        }

        const command = this.commandMap.get(commandKey(name));
        if (command && (command.name !== 'Paste') && (command.enabled || (this.inFlight.size > 0))) {
            e.preventDefault();
            if (!this.waiting || command.local) {
                this.runCommand(command, null, true);
            }

            return;
        }

        if (this.readyKey(name)) {
            e.preventDefault();
        }
    }

    runCommand(command, argument, force) {
        if (!command || (!command.enabled && !force)) {
            return;
        }

        if (command.local) {
            this.zoomCommand(command.name);
            return;
        }

        const selection = this.selectionPayload();
        const run = this.chain.then(async () => {
            await this.idle();
            await this.answered(this.dotnet.invokeMethodAsync('ExecuteCommandAsync', command.name, argument ?? null, selection));
        }).catch(() => { });
        this.chain = run;
    }

    paste(e) {
        if (!this.root.contains(document.activeElement)) {
            return;
        }

        const fromSink = e.target === this.sink;
        if (!fromSink && e.target?.closest?.(InputSelector)) {
            return;
        }

        e.preventDefault();
        if (this.editState === 'committing') {
            return;
        }

        const text = e.clipboardData?.getData('text/plain') ?? '';
        if (fromSink && this.isEditing()) {
            this.insertText(parseClipboard(text)[0]?.[0] ?? '');
            this.followPopup();
            return;
        }

        if (!this.state.byResource && (this.copiedText !== null) && sameText(text, this.copiedText)) {
            this.runCommand(this.command('Paste'), null, true);
            return;
        }

        this.pasteCells(text);
    }

    writeClipboard(text) {
        this.copiedText = text;
        navigator.clipboard?.writeText(text).catch(() => { });
    }

    contextMenu(e) {
        if (e.target.closest('.mussel-gantt-float')) {
            return;
        }

        e.preventDefault();
        if (this.preview || (this.pointerType === 'touch')) {
            return;
        }

        const head = e.target.closest('.mussel-gantt-colhead');
        if (head) {
            this.openMenu('column', head.dataset.col, e.clientX, e.clientY);
            return;
        }

        const cell = e.target.closest('.mussel-gantt-table .mussel-gantt-cell');
        if (cell) {
            const row = cell.closest('.mussel-gantt-row');
            const index = Number(row.getAttribute('aria-rowindex')) - 2;
            const id = row.dataset.id ?? null;
            if (!this.cellSelected(index, cell.dataset.col, id)) {
                this.cellDown(cell, {});
            }

            this.openMenu(cell.classList.contains('mussel-gantt-number') ? 'task' : 'cell', cell.dataset.col, e.clientX, e.clientY);
            return;
        }

        if (e.target.closest('.mussel-gantt-body')) {
            const hit = this.hitTest(this.point(e), false);
            if (hit.kind === 'bar') {
                if (!this.isSelected(hit.task.id, hit.task.row)) {
                    this.selectTask(hit.task.id, hit.task.row, {}, true);
                }

                this.openMenu('task', null, e.clientX, e.clientY);
                return;
            }

            if ((hit.kind === 'link') || (hit.kind === 'reconnect')) {
                if (!this.selection.links.has(linkKey(hit.predecessor, hit.successor))) {
                    this.selectLink(hit.predecessor, hit.successor, null);
                }

                this.openMenu('dependency', null, e.clientX, e.clientY);
                return;
            }

            this.openMenu('task', null, e.clientX, e.clientY);
        }
    }

    cellSelected(row, col, id) {
        const s = this.selection;
        if (s.rows) {
            return (id !== null) && this.isSelected(id, row);
        }

        if (s.active && (s.active.row === row) && (s.active.col === col)) {
            return true;
        }

        if (!s.cols || (s.from < 0)) {
            return false;
        }

        const columns = this.columns();
        const index = columns.indexOf(col);
        return (row >= Math.min(s.from, s.to)) && (row <= Math.max(s.from, s.to)) &&
            (index >= Math.min(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1]))) && (index <= Math.max(columns.indexOf(s.cols[0]), columns.indexOf(s.cols[1])));
    }

    keyMenu() {
        if (this.selection.links.size > 0) {
            const [predecessor, successor] = splitKey([...this.selection.links][0]);
            const path = this.linkPath(predecessor, successor);
            const rect = (path ?? this.root).getBoundingClientRect();
            this.openMenu('dependency', null, rect.left + (rect.width / 2), rect.top + (rect.height / 2), true);
            return;
        }

        const cell = this.root.querySelector('.mussel-gantt-active');
        if (cell) {
            const rect = cell.getBoundingClientRect();
            this.openMenu(cell.classList.contains('mussel-gantt-number') ? 'task' : 'cell', cell.dataset.col, rect.left, rect.bottom, true);
            return;
        }

        const bar = this.root.querySelector(`.mussel-gantt-chart .mussel-gantt-task.${Selected}`);
        const rect = (bar ?? this.root).getBoundingClientRect();
        this.openMenu('task', null, rect.left, rect.bottom, true);
    }

    async openMenu(kind, columnId, x, y, byKey) {
        this.closeMenu();
        const ticket = (this.menuTicket ?? 0) + 1;
        this.menuTicket = ticket;
        let entries = [];
        try {
            entries = await this.answered(this.dotnet.invokeMethodAsync('MenuAsync', kind, columnId ?? null, this.selectionPayload()));
        } catch {
            return;
        }

        if ((ticket !== this.menuTicket) || this.disposed || !entries?.length) {
            return;
        }

        const element = html('div', 'mussel-gantt-menu');
        element.setAttribute('role', 'menu');
        const checks = entries.some(entry => typeof entry.checked === 'boolean');
        entries.forEach((entry, index) => {
            if (!entry.name) {
                const separator = html('div', 'mussel-gantt-menu-separator');
                separator.setAttribute('role', 'separator');
                element.append(separator);
                return;
            }

            const item = html('div', 'mussel-gantt-menu-item');
            const checkable = typeof entry.checked === 'boolean';
            item.setAttribute('role', checkable ? 'menuitemcheckbox' : 'menuitem');
            if (checkable) {
                item.setAttribute('aria-checked', String(entry.checked));
            }

            item.dataset.index = String(index);
            if (!entry.enabled) {
                item.setAttribute('aria-disabled', 'true');
            }

            const label = html('span', 'mussel-gantt-menu-label', entry.label);
            if (checks) {
                const check = html('span', 'mussel-gantt-menu-check');
                check.setAttribute('aria-hidden', 'true');
                label.prepend(check);
            }

            item.append(label);
            if (entry.key) {
                item.append(html('span', 'mussel-gantt-menu-key', entry.key));
            }

            element.append(item);
        });
        element.addEventListener('click', ev => {
            const item = ev.target.closest('.mussel-gantt-menu-item');
            if (item) {
                this.runMenu(Number(item.dataset.index));
            }
        });
        element.addEventListener('pointerover', ev => {
            const item = ev.target.closest('.mussel-gantt-menu-item');
            if (item && !item.hasAttribute('aria-disabled')) {
                this.highlightMenu(Number(item.dataset.index));
            }
        });
        element.addEventListener('contextmenu', ev => ev.preventDefault());
        this.float().append(element);
        this.menu = { element, entries, index: -1 };
        const box = element.getBoundingClientRect();
        const left = x + box.width > window.innerWidth ? x - box.width : x;
        const top = y + box.height > window.innerHeight ? y - box.height : y;
        element.style.left = `${Math.round(Math.max(0, Math.min(left, window.innerWidth - box.width)))}px`;
        element.style.top = `${Math.round(Math.max(0, Math.min(top, window.innerHeight - box.height)))}px`;
        if (byKey) {
            this.highlightMenu(nextMenuIndex(entries, -1, 1));
        }
    }

    highlightMenu(index) {
        if (!this.menu) {
            return;
        }

        this.menu.index = index;
        for (const item of this.menu.element.querySelectorAll('.mussel-gantt-menu-item')) {
            item.classList.toggle('mussel-gantt-menu-focus', Number(item.dataset.index) === index);
        }
    }

    closeMenu() {
        if (!this.menu) {
            return;
        }

        this.menu.element.remove();
        this.menu = null;
    }

    menuKey(e) {
        const menu = this.menu;
        switch (e.key) {
            case 'ArrowDown':
            case 'ArrowUp':
                this.highlightMenu(nextMenuIndex(menu.entries, menu.index, e.key === 'ArrowDown' ? 1 : -1));
                return true;
            case 'Home':
            case 'End':
                this.highlightMenu(nextMenuIndex(menu.entries, -1, e.key === 'Home' ? 1 : -1));
                return true;
            case 'Enter':
            case ' ':
                if (menu.index >= 0) {
                    this.runMenu(menu.index);
                } else {
                    this.closeMenu();
                }

                return true;
            case 'Escape':
            case 'Tab':
                this.closeMenu();
                return true;
            case 'Shift':
            case 'Control':
            case 'Alt':
            case 'Meta':
            case 'ContextMenu':
                return true;
            case 'F10':
                return e.shiftKey;
            default:
                this.closeMenu();
                return false;
        }
    }

    runMenu(index) {
        const entry = this.menu?.entries[index];
        if (!entry?.name || !entry.enabled) {
            return;
        }

        this.closeMenu();
        if (entry.name === 'Paste') {
            this.menuPaste();
            return;
        }

        const selection = this.selectionPayload();
        this.chain = this.chain.then(async () => {
            await this.idle();
            await this.answered(this.dotnet.invokeMethodAsync('MenuItemAsync', entry.name, entry.argument ?? null, selection));
        }).catch(() => { });
    }

    menuPaste() {
        const read = navigator.clipboard?.readText?.();
        if (!read) {
            this.runCommand(this.command('Paste'));
            return;
        }

        read.then(text => {
            if ((this.copiedText !== null) && sameText(text, this.copiedText)) {
                this.runCommand(this.command('Paste'));
            }
        }).catch(() => this.runCommand(this.command('Paste')));
    }

    openDependency(info) {
        this.closeDialog();
        const texts = this.texts;
        const element = html('div', 'mussel-gantt-dialog');
        element.setAttribute('role', 'dialog');
        element.setAttribute('aria-modal', 'true');
        element.setAttribute('aria-label', texts.dependencyTitle ?? '');
        element.append(html('div', 'mussel-gantt-dialog-title', texts.dependencyTitle ?? ''));
        const grid = html('div', 'mussel-gantt-dialog-grid');
        grid.append(html('span', 'mussel-gantt-dialog-label', texts.predecessorLabel ?? ''), html('span', 'mussel-gantt-dialog-value', info.predecessor));
        grid.append(html('span', 'mussel-gantt-dialog-label', texts.successorLabel ?? ''), html('span', 'mussel-gantt-dialog-value', info.successor));
        const typeLabel = html('label', 'mussel-gantt-dialog-label', texts.typeLabel ?? '');
        const select = html('select', 'mussel-gantt-dialog-type');
        (texts.dependencyTypes ?? LinkTypeNames).forEach((name, index) => {
            const option = html('option', null, name);
            option.value = String(index);
            option.selected = index === info.type;
            select.append(option);
        });
        const lagLabel = html('label', 'mussel-gantt-dialog-label', texts.lagLabel ?? '');
        const lag = html('input', 'mussel-gantt-dialog-lag');
        lag.type = 'text';
        lag.value = info.lag;
        const id = `mussel-gantt-dialog-${Math.random().toString(36).slice(2)}`;
        select.id = `${id}-type`;
        lag.id = `${id}-lag`;
        typeLabel.htmlFor = select.id;
        lagLabel.htmlFor = lag.id;
        grid.append(typeLabel, select, lagLabel, lag);
        element.append(grid);
        const reason = html('div', 'mussel-gantt-dialog-reason');
        reason.hidden = true;
        reason.setAttribute('role', 'alert');
        element.append(reason);
        const buttons = html('div', 'mussel-gantt-dialog-buttons');
        const remove = html('button', 'mussel-gantt-dialog-delete', texts.deleteText ?? '');
        const ok = html('button', 'mussel-gantt-dialog-ok', texts.okText ?? '');
        const cancel = html('button', 'mussel-gantt-dialog-cancel', texts.cancelText ?? '');
        for (const button of [remove, ok, cancel]) {
            button.type = 'button';
        }

        buttons.append(remove, html('span', 'mussel-gantt-dialog-space'), ok, cancel);
        element.append(buttons);
        const submit = async () => {
            if (this.state.readOnly) {
                return;
            }

            ok.disabled = true;
            let result = null;
            try {
                result = await this.answered(this.dotnet.invokeMethodAsync('CommitDependencyAsync', info.predecessorId, info.successorId, Number(select.value), lag.value, this.rejections));
            } catch {
                result = null;
            }

            ok.disabled = false;
            if (result) {
                this.rejections = result.rejections;
            }

            if (result?.accepted) {
                this.closeDialog();
                this.focus();
                return;
            }

            reason.textContent = result?.reason ?? '';
            reason.hidden = !result?.reason;
        };
        ok.addEventListener('click', submit);
        cancel.addEventListener('click', () => {
            this.closeDialog();
            this.focus();
        });
        remove.addEventListener('click', () => {
            this.closeDialog();
            this.focus();
            this.selection = { ...emptySelection(), active: this.selection.active, links: new Set([linkKey(info.predecessorId, info.successorId)]) };
            this.applySelection();
            this.runCommand(this.command('Delete'), null, true);
        });
        element.addEventListener('keydown', ev => {
            if (ev.key === 'Escape') {
                ev.preventDefault();
                ev.stopPropagation();
                this.closeDialog();
                this.focus();
            } else if ((ev.key === 'Enter') && !(ev.target instanceof HTMLButtonElement)) {
                ev.preventDefault();
                submit();
            }
        });
        remove.disabled = this.state.readOnly;
        ok.disabled = this.state.readOnly;
        select.disabled = this.state.readOnly;
        lag.disabled = this.state.readOnly;
        this.float().append(element);
        const rect = this.root.getBoundingClientRect();
        element.style.left = `${Math.round(rect.left + (rect.width / 2))}px`;
        element.style.top = `${Math.round(rect.top + (rect.height / 2))}px`;
        this.dialog = { element };
        select.focus();
    }

    closeDialog() {
        if (!this.dialog) {
            return;
        }

        this.dialog.element.remove();
        this.dialog = null;
    }

    createSink() {
        const sink = html('textarea', 'mussel-gantt-sink');
        sink.rows = 1;
        sink.wrap = 'off';
        sink.spellcheck = false;
        sink.setAttribute('autocomplete', 'off');
        sink.setAttribute('autocorrect', 'off');
        sink.setAttribute('autocapitalize', 'off');
        sink.setAttribute('aria-label', this.texts.cellInputLabel ?? '');
        this.float().append(sink);
        this.listen(sink, 'input', e => this.sinkInput(e));
        this.listen(sink, 'compositionstart', () => this.compositionStart());
        this.listen(sink, 'compositionend', () => {
            this.compositionEndAt = performance.now();
        });
        this.listen(sink, 'copy', e => this.copyCells(e, false));
        this.listen(sink, 'cut', e => this.copyCells(e, true));
        return sink;
    }

    setResources(names) {
        this.resources = names ?? [];
    }

    setCalendarNames(names) {
        this.calendarNames = names ?? [];
    }

    cellAt(row, col) {
        return this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[aria-rowindex="${row + 2}"] .mussel-gantt-cell[data-col="${CSS.escape(col ?? '')}"]`);
    }

    activeCell() {
        const active = this.selection.active;
        return active ? this.cellAt(active.row, active.col) : null;
    }

    columnKind(col) {
        return this.root.querySelector(`.mussel-gantt-corner .mussel-gantt-colhead[data-col="${CSS.escape(col ?? '')}"]`)?.dataset.kind ?? null;
    }

    isEditing() {
        return (this.editState === 'input') || (this.editState === 'edit');
    }

    canEditCell() {
        if (this.state.readOnly || (this.editState === 'committing')) {
            return false;
        }

        const cell = this.activeCell();
        return Boolean(cell) && !cell.hasAttribute('aria-readonly');
    }

    cellEditableAt(row, col) {
        const cell = this.cellAt(row, col);
        return cell ? !cell.hasAttribute('aria-readonly') : null;
    }

    taskIdAt(row) {
        const element = this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[aria-rowindex="${row + 2}"]`);
        const active = this.selection.active;
        return element?.dataset.id ?? ((active?.row === row) ? active.id : null);
    }

    refreshActive() {
        const active = this.selection.active;
        if (!active || active.id) {
            return;
        }

        const id = this.root.querySelector(`.mussel-gantt-table .mussel-gantt-row[aria-rowindex="${active.row + 2}"]`)?.dataset.id;
        if (id) {
            const next = { ...this.selection, active: { ...active, id }, tasks: new Set(this.selection.tasks) };
            if (!next.rows && (next.from < 0)) {
                next.tasks.add(id);
            }

            this.setSelection(next);
        }
    }

    placeSink() {
        const sink = this.sink;
        const cell = this.activeCell();
        sink.readOnly = !this.isEditing() && !this.canEditCell();
        for (const entry of this.pending) {
            for (const ghost of entry.ghosts) {
                if (ghost.cell) {
                    this.placeOver(ghost, this.cellAt(ghost.cell.row, ghost.cell.col));
                }
            }
        }

        if (!cell) {
            sink.style.left = '-10000px';
            sink.style.top = '0px';
            this.placeDrop(null);
            this.placeFill();
            return;
        }

        this.placeFill();
        const rect = cell.getBoundingClientRect();
        sink.style.left = `${Math.round(rect.left)}px`;
        sink.style.top = `${Math.round(rect.top)}px`;
        sink.style.height = `${Math.round(rect.height)}px`;
        this.cellWidth = rect.width;
        this.fitSink();
        this.placeDrop(rect);
        this.placePopup(rect);
    }

    placeOver(element, cell) {
        if (!cell) {
            element.hidden = true;
            return;
        }

        const rect = cell.getBoundingClientRect();
        element.hidden = false;
        element.style.left = `${Math.round(rect.left)}px`;
        element.style.top = `${Math.round(rect.top)}px`;
        element.style.width = `${Math.round(rect.width)}px`;
        element.style.height = `${Math.round(rect.height)}px`;
    }

    fitSink() {
        const sink = this.sink;
        sink.style.width = `${Math.round(this.cellWidth ?? 0)}px`;
        if (this.isEditing() && (sink.scrollWidth > sink.clientWidth)) {
            sink.style.width = `${sink.scrollWidth + 4}px`;
        }
    }

    sinkInput() {
        if (this.editState === 'ready') {
            if (!this.canEditCell()) {
                this.sink.value = '';
                return;
            }

            this.beginInput(null);
        }

        this.fitSink();
        this.followPopup();
    }

    followPopup() {
        if (!this.isEditing()) {
            return;
        }

        const kind = this.dropKind();
        if (kind === 'list') {
            this.showList(false);
            return;
        }

        const popup = this.popup;
        if ((kind === 'check') && (popup?.kind === 'check')) {
            popup.units = assignedUnits(this.sink.value, this.texts.listSeparators, this.resources);
            popup.checked = new Set(popup.items.filter(x => popup.units.has(x.toUpperCase())));
            this.renderPopup();
        }
    }

    listChoices() {
        switch (this.columnKind(this.selection.active?.col)) {
            case 'Constraint':
                return this.texts.constraintTypes;
            case 'Calendar':
                return this.calendarNames;
            case 'IgnoreResourceCalendars':
                return [this.texts.yesText, this.texts.noText].filter(x => x);
            default:
                return this.texts.modes;
        }
    }

    showList(all) {
        const choices = this.listChoices() ?? [];
        const text = this.sink.value;
        const items = all ? choices.slice() : filterItems(choices, text);
        this.closePopup();
        if (items.length === 0) {
            return;
        }

        const current = currentItem(items, text);
        this.popup = { kind: 'list', items, index: all ? current : Math.max(current, 0) };
        this.renderPopup();
    }

    compositionStart() {
        this.hideReason();
        if ((this.editState === 'ready') && this.canEditCell()) {
            this.beginInput(null);
        }
    }

    beginInput(text) {
        this.editState = 'input';
        this.editCell = { ...this.selection.active, version: this.data().version };
        if (text !== null) {
            this.sink.value = text;
            this.sink.setSelectionRange(text.length, text.length);
        }

        this.sink.classList.add('mussel-gantt-editing');
        this.sink.classList.remove('mussel-gantt-invalid');
        this.closeMenu();
        this.hideReason();
        this.placeSink();
    }

    beginEdit() {
        if (!this.canEditCell()) {
            return false;
        }

        this.beginInput(this.activeEditText());
        this.editState = 'edit';
        return true;
    }

    finishEdit() {
        this.closePopup();
        this.sink.value = '';
        this.sink.classList.remove('mussel-gantt-editing', 'mussel-gantt-invalid');
        this.editState = 'ready';
        this.editCell = null;
        this.placeSink();
    }

    activeEditText() {
        const cell = this.activeCell();
        return cell ? (cell.dataset.edit ?? cell.textContent.trim()) : '';
    }

    todayText() {
        return formatEditDate(Number(this.root.dataset.today), this.texts);
    }

    insertText(text) {
        this.sink.setRangeText(text, this.sink.selectionStart, this.sink.selectionEnd, 'end');
        this.fitSink();
    }

    cellPoint(cell) {
        const element = cell ? this.cellAt(cell.row, cell.col) : null;
        if (!element) {
            return this.reasonPoint();
        }

        const rect = element.getBoundingClientRect();
        return { x: rect.left, y: rect.bottom + 2 };
    }

    pendingCell(cell, text) {
        const element = this.cellAt(cell.row, cell.col);
        if (!element) {
            return null;
        }

        const overlay = html('div', 'mussel-gantt-pending-cell', text.split(/\r?\n/)[0]);
        overlay.cell = cell;
        this.float().append(overlay);
        this.placeOver(overlay, element);
        return overlay;
    }

    async commitEdit(then, force) {
        const cell = this.editCell;
        if (!cell) {
            this.finishEdit();
            then?.();
            return;
        }

        const text = this.sink.value;
        const previous = this.editState;
        const call = () => this.dotnet.invokeMethodAsync('CommitCellAsync', cell.id ?? null, cell.col, text, cell.version, this.rejections, this.selectionPayload());
        if (force || (!this.state.wait && cell.id)) {
            const overlay = this.pendingCell(cell, text);
            this.finishEdit();
            const entry = this.entry(overlay ? [overlay] : [], [], this.cellPoint(cell));
            entry.accepted = result => this.cellAccepted(cell, result);
            entry.sticky = true;
            this.commit(entry, call);
            then?.();
            return;
        }

        this.editState = 'committing';
        this.sink.readOnly = true;
        this.closePopup();
        let result = null;
        try {
            result = await this.answered(call());
        } catch {
            result = null;
            this.rejections = AllRejections;
        }

        if (this.disposed) {
            return;
        }

        if (result) {
            this.rejections = result.rejections;
        }

        if (result?.accepted) {
            this.cellAccepted(cell, result);
            this.finishEdit();
            then?.();
            this.announce(result.reason ?? result.notice);
            if (result.reason) {
                this.showReason(result.reason, this.cellPoint(cell), true);
            }

            this.replayKeys();
            return;
        }

        this.announce(result?.reason);
        if (this.state.revert || !result?.reason) {
            this.finishEdit();
            then?.();
            this.showReason(result?.reason ?? '', this.cellPoint(cell), true);
            this.replayKeys();
            return;
        }

        this.keyQueue = [];
        this.editState = previous;
        this.sink.classList.add('mussel-gantt-invalid');
        this.placeSink();
        this.showReason(result.reason ?? '', this.cellPoint(cell), true);
    }

    cellAccepted(cell, result) {
        const active = this.selection.active;
        if (result?.id && !cell.id && active && (active.row === cell.row) && !active.id) {
            this.selection = { ...this.selection, active: { ...active, id: result.id } };
        }
    }

    replayKeys() {
        const queue = this.keyQueue;
        this.keyQueue = [];
        for (const key of queue) {
            if (this.editState === 'committing') {
                this.keyQueue.push(key);
                continue;
            }

            const printable = (key.key.length === 1) && !key.ctrlKey && !key.metaKey && !key.altKey;
            if (printable && (this.editState === 'ready')) {
                if (this.canEditCell()) {
                    this.beginInput(key.key);
                    this.followPopup();
                }

                continue;
            }

            if (printable && this.isEditing()) {
                this.insertText(key.key);
                this.followPopup();
                continue;
            }

            this.keyDown({ ...key, target: this.sink, preventDefault() { }, stopPropagation() { } });
        }
    }

    queueKey(e) {
        const printable = (e.key.length === 1) && !e.ctrlKey && !e.metaKey && !e.altKey;
        const history = (e.ctrlKey || e.metaKey) && !e.altKey && ['z', 'y'].includes(e.key.toLowerCase());
        if (printable || history || QueuedKeys.includes(e.key)) {
            e.preventDefault();
            this.keyQueue.push({ key: e.key, code: e.code, ctrlKey: e.ctrlKey, shiftKey: e.shiftKey, altKey: e.altKey, metaKey: e.metaKey });
            return;
        }

        if (['Ctrl+A', 'Ctrl+D', 'Ctrl+;', 'Shift+F10', 'ContextMenu'].includes(keyName(e, this.mac))) {
            e.preventDefault();
        }
    }

    editingKey(e, name) {
        const kind = this.columnKind(this.editCell?.col);
        switch (name) {
            case 'Escape':
                if (this.popup) {
                    this.closePopup();
                } else {
                    this.finishEdit();
                }

                this.hideReason();
                return true;
            case 'Enter':
            case 'Shift+Enter':
                this.commitEdit(() => this.enterMove(name !== 'Enter'));
                return true;
            case 'Alt+Enter':
                if (kind === 'Notes') {
                    this.insertText('\n');
                }

                return true;
            case 'Ctrl+Enter':
                if (this.hasCellRange()) {
                    const text = this.sink.value;
                    this.finishEdit();
                    this.fillCells(text);
                } else {
                    this.commitEdit(null);
                }

                return true;
            case 'Tab':
            case 'Shift+Tab':
                this.commitEdit(() => this.tabMove(name !== 'Tab'));
                return true;
            case 'F2':
                this.editState = this.editState === 'input' ? 'edit' : 'input';
                return true;
            case 'Alt+ArrowDown':
                this.toggleDrop();
                return true;
            case 'Alt+ArrowUp':
                this.closePopup();
                return true;
            case 'Ctrl+;':
                this.insertText(this.todayText());
                return true;
            default:
                break;
        }

        if ((this.editState === 'input') && /^(Ctrl\+)?(Shift\+)?(ArrowUp|ArrowDown|ArrowLeft|ArrowRight|PageUp|PageDown)$/.test(name)) {
            this.commitEdit(() => this.readyKey(name));
            return true;
        }

        return false;
    }

    readyKey(name) {
        switch (name) {
            case 'ArrowUp':
                this.moveBy(-1, 0);
                return true;
            case 'ArrowDown':
                this.moveBy(1, 0);
                return true;
            case 'ArrowLeft':
                this.moveBy(0, -1);
                return true;
            case 'ArrowRight':
                this.moveBy(0, 1);
                return true;
            case 'Shift+ArrowUp':
                this.extendBy(-1, 0);
                return true;
            case 'Shift+ArrowDown':
                this.extendBy(1, 0);
                return true;
            case 'Shift+ArrowLeft':
                this.extendBy(0, -1);
                return true;
            case 'Shift+ArrowRight':
                this.extendBy(0, 1);
                return true;
            case 'Ctrl+ArrowUp':
            case 'Ctrl+Shift+ArrowUp':
                this.jump(-1, 0, name.includes('Shift'));
                return true;
            case 'Ctrl+ArrowDown':
            case 'Ctrl+Shift+ArrowDown':
                this.jump(1, 0, name.includes('Shift'));
                return true;
            case 'Ctrl+ArrowLeft':
            case 'Ctrl+Shift+ArrowLeft':
                this.jump(0, -1, name.includes('Shift'));
                return true;
            case 'Ctrl+ArrowRight':
            case 'Ctrl+Shift+ArrowRight':
                this.jump(0, 1, name.includes('Shift'));
                return true;
            case 'Home':
            case 'Shift+Home':
                this.jump(0, -1, name !== 'Home');
                return true;
            case 'End':
            case 'Shift+End':
                this.jump(0, 1, name !== 'End');
                return true;
            case 'Ctrl+Home':
                this.moveTo(0, this.columns()[0]);
                return true;
            case 'Ctrl+Shift+Home':
                this.extendTo(0, this.columns()[0]);
                return true;
            case 'Ctrl+End':
                this.moveTo(this.lastTaskRow(), this.columns().at(-1));
                return true;
            case 'Ctrl+Shift+End':
                this.extendTo(this.lastTaskRow(), this.columns().at(-1));
                return true;
            case 'PageUp':
            case 'PageDown':
            case 'Shift+PageUp':
            case 'Shift+PageDown':
                this.page(name.endsWith('PageUp') ? -1 : 1, name.startsWith('Shift'));
                return true;
            case 'Enter':
            case 'Shift+Enter':
                this.enterMove(name !== 'Enter');
                return true;
            case 'Tab':
            case 'Shift+Tab':
                this.tabMove(name !== 'Tab');
                return true;
            case 'F2':
                this.beginEdit();
                return true;
            case 'Backspace':
                if (this.canEditCell()) {
                    this.beginInput('');
                }

                return true;
            case 'Alt+ArrowDown':
                this.openDrop();
                return true;
            case 'Ctrl+;':
                if (this.canEditCell()) {
                    this.beginInput(this.todayText());
                }

                return true;
            case 'Ctrl+Enter':
                this.fillCells(this.activeEditText());
                return true;
            case 'Ctrl+D':
                this.fillDown();
                return true;
            default:
                return false;
        }
    }

    moveTo(row, col, keep) {
        const rows = this.data().rows;
        if ((rows === 0) || !col) {
            return;
        }

        const target = Math.max(0, Math.min(rows - 1, row));
        const id = this.taskIdAt(target);
        if (keep) {
            this.setSelection({ ...this.selection, active: { id, row: target, col } });
        } else {
            const next = emptySelection();
            next.active = { id, row: target, col };
            next.anchor = { id, row: target, col };
            next.cols = [col, col];
            if (id) {
                next.tasks.add(id);
            }

            this.tabStart = null;
            this.setSelection(next);
        }

        this.scrollToCell(target, col);
    }

    scrollToCell(row, col) {
        const d = this.data();
        const top = this.rowTop(row, d);
        const bottom = this.rowBottom(row, d);
        const height = Math.max(d.rowHeight, this.scroller.clientHeight - (d.rowHeight * 2));
        if (top < this.scroller.scrollTop) {
            this.scroller.scrollTop = top;
        } else if (bottom > this.scroller.scrollTop + height) {
            this.scroller.scrollTop = Math.min(top, bottom - height);
        }

        const flow = this.root.querySelector('.mussel-gantt-corner .mussel-gantt-flow');
        const head = flow?.querySelector(`.mussel-gantt-colhead[data-col="${CSS.escape(col)}"]`);
        const clip = this.root.querySelector('.mussel-gantt-corner .mussel-gantt-flowclip');
        if (head && clip) {
            this.setShift(revealShift(this.shift, head.offsetLeft - flow.offsetLeft, head.offsetWidth, clip.clientWidth));
        }

        this.request();
        requestAnimationFrame(() => this.placeSink());
    }

    moveBy(dr, dc) {
        const active = this.selection.active;
        if (!active) {
            return;
        }

        const columns = this.columns();
        const index = Math.max(0, Math.min(columns.length - 1, columns.indexOf(active.col) + dc));
        this.moveTo(active.row + dr, columns[index]);
    }

    extendBy(dr, dc) {
        const s = this.selection;
        if (!s.active) {
            return;
        }

        const columns = this.columns();
        const focus = s.focusCell ?? { row: s.active.row, col: s.active.col };
        const row = Math.max(0, Math.min(this.data().rows - 1, focus.row + dr));
        const col = columns[Math.max(0, Math.min(columns.length - 1, columns.indexOf(focus.col) + dc))];
        this.extendTo(row, col);
    }

    extendTo(row, col) {
        const s = this.selection;
        const anchor = s.anchor ?? s.active;
        if (!anchor) {
            return;
        }

        const next = { ...s, tasks: new Set(), excluded: new Set(), links: new Set(), rows: false, from: anchor.row, to: row, cols: [anchor.col, col], focusCell: { row, col } };
        this.setSelection(next);
        this.scrollToCell(row, col);
    }

    jump(dr, dc, extend) {
        const s = this.selection;
        if (!s.active) {
            return;
        }

        const columns = this.columns();
        const focus = extend ? (s.focusCell ?? s.active) : s.active;
        const row = dr < 0 ? 0 : dr > 0 ? this.lastTaskRow() : focus.row;
        const col = dc < 0 ? columns[0] : dc > 0 ? columns.at(-1) : focus.col;
        if (extend) {
            this.extendTo(row, col);
        } else {
            this.moveTo(row, col);
        }
    }

    page(step, extend) {
        const s = this.selection;
        if (!s.active) {
            return;
        }

        const d = this.data();
        const rows = Math.max(1, Math.floor((this.scroller.clientHeight - (d.rowHeight * 2)) / d.rowHeight) - 1);
        if (extend) {
            const focus = s.focusCell ?? s.active;
            this.extendTo(Math.max(0, Math.min(d.rows - 1, focus.row + (step * rows))), focus.col);
            return;
        }

        this.moveTo(s.active.row + (step * rows), s.active.col);
    }

    lastTaskRow() {
        return Math.max(0, this.state.adds ? this.data().rows - 2 : this.data().rows - 1);
    }

    rangeBounds() {
        const s = this.selection;
        if (!s.active) {
            return null;
        }

        const columns = this.columns();
        const cols = s.cols ?? [s.active.col, s.active.col];
        const first = s.from >= 0 ? s.from : s.active.row;
        const last = s.to >= 0 ? s.to : s.active.row;
        const left = columns.indexOf(cols[0]);
        const right = columns.indexOf(cols[1]);
        return { top: Math.min(first, last), bottom: Math.max(first, last), left: Math.max(0, Math.min(left, right)), right: Math.max(left, right), columns };
    }

    hasCellRange() {
        const bounds = this.rangeBounds();
        return Boolean(bounds) && !this.selection.rows && ((bounds.top !== bounds.bottom) || (bounds.left !== bounds.right));
    }

    enterMove(back) {
        const active = this.selection.active;
        if (!active) {
            return;
        }

        if (this.hasCellRange()) {
            this.moveInRange('col', back);
            return;
        }

        const col = (!back && this.tabStart) ? this.tabStart : active.col;
        const row = nextIndex(this.data().rows, active.row, back ? -1 : 1, x => this.cellEditableAt(x, col) !== false);
        if (row >= 0) {
            this.moveTo(row, col);
        }
    }

    tabMove(back) {
        const active = this.selection.active;
        if (!active) {
            return;
        }

        if (this.hasCellRange()) {
            this.moveInRange('row', back);
            return;
        }

        const columns = this.columns();
        const width = columns.length;
        const position = (active.row * width) + columns.indexOf(active.col);
        const next = nextIndex(this.data().rows * width, position, back ? -1 : 1, x => this.cellEditableAt(Math.floor(x / width), columns[x % width]) !== false);
        if (next < 0) {
            return;
        }

        const start = this.tabStart ?? active.col;
        const row = Math.floor(next / width);
        this.moveTo(row, columns[next % width]);
        if (!back && (row === active.row)) {
            this.tabStart = start;
        }
    }

    moveInRange(order, back) {
        const bounds = this.rangeBounds();
        const active = this.selection.active;
        const cells = [];
        if (order === 'row') {
            for (let r = bounds.top; r <= bounds.bottom; r++) {
                for (let c = bounds.left; c <= bounds.right; c++) {
                    cells.push([r, bounds.columns[c]]);
                }
            }
        } else {
            for (let c = bounds.left; c <= bounds.right; c++) {
                for (let r = bounds.top; r <= bounds.bottom; r++) {
                    cells.push([r, bounds.columns[c]]);
                }
            }
        }

        const index = cells.findIndex(x => (x[0] === active.row) && (x[1] === active.col));
        for (let i = 1; i <= cells.length; i++) {
            const [row, col] = cells[(((index + (back ? -i : i)) % cells.length) + cells.length) % cells.length];
            if (this.cellEditableAt(row, col) !== false) {
                this.moveTo(row, col, true);
                return;
            }
        }
    }

    sendCells(method, ...args) {
        const entry = this.entry([], [], this.reasonPoint());
        entry.sticky = true;
        this.commit(entry, () => this.dotnet.invokeMethodAsync(method, ...args, this.rejections, this.selectionPayload()));
    }

    fillCells(text) {
        if (!this.editable() || !this.hasCellRange()) {
            return;
        }

        const b = this.rangeBounds();
        this.sendCells('FillCellsAsync', b.top, b.bottom, b.columns[b.left], b.columns[b.right], text, this.data().rowStamp);
    }

    fillDown() {
        const b = this.rangeBounds();
        if (!this.editable() || !b) {
            return;
        }

        const top = b.top === b.bottom ? b.top - 1 : b.top;
        if (top >= 0) {
            this.sendCells('FillCellsAsync', top, b.bottom, b.columns[b.left], b.columns[b.right], null, this.data().rowStamp);
        }
    }

    clearCells() {
        const b = this.rangeBounds();
        if (this.editable() && b) {
            this.sendCells('ClearCellsAsync', b.top, b.bottom, b.columns[b.left], b.columns[b.right], this.data().rowStamp);
        }
    }

    renderedRange(b) {
        const rows = [];
        for (let r = b.top; r <= b.bottom; r++) {
            const row = [];
            for (let c = b.left; c <= b.right; c++) {
                const cell = this.cellAt(r, b.columns[c]);
                if (!cell) {
                    return null;
                }

                row.push(cell.dataset.edit ?? cell.textContent.trim());
            }

            rows.push(row);
        }

        return rows;
    }

    copyCells(e, cut) {
        if ((this.editState !== 'ready') || this.selection.rows || !this.selection.active) {
            return;
        }

        e.preventDefault();
        const b = this.rangeBounds();
        const stamp = this.data().rowStamp;
        const clear = () => {
            if (cut && this.editable()) {
                this.sendCells('ClearCellsAsync', b.top, b.bottom, b.columns[b.left], b.columns[b.right], stamp);
            }
        };
        const rendered = this.renderedRange(b);
        if (rendered && e.clipboardData) {
            e.clipboardData.setData('text/plain', toTsv(rendered));
            clear();
            return;
        }

        this.dotnet.invokeMethodAsync('CopyCellsAsync', b.top, b.bottom, b.columns[b.left], b.columns[b.right], stamp)
            .then(text => (text === null) ? null : Promise.resolve(navigator.clipboard?.writeText(text)).then(clear))
            .catch(() => { });
    }

    pasteCells(text) {
        if (!this.editable() || !this.selection.active) {
            return;
        }

        const values = parseClipboard(text);
        if (values.length === 0) {
            return;
        }

        const single = (values.length === 1) && (values[0].length === 1);
        if (single && !this.hasCellRange()) {
            if (this.canEditCell()) {
                this.beginInput(values[0][0]);
                this.commitEdit(null);
            }

            return;
        }

        if (single) {
            this.fillCells(values[0][0]);
            return;
        }

        const b = this.rangeBounds();
        this.sendCells('PasteCellsAsync', b.top, b.columns[b.left], values, this.data().rowStamp);
    }

    dropKind() {
        switch (this.columnKind(this.selection.active?.col)) {
            case 'Start':
            case 'Finish':
            case 'Deadline':
            case 'ConstraintDate':
                return 'calendar';
            case 'Mode':
            case 'Constraint':
            case 'Calendar':
            case 'IgnoreResourceCalendars':
                return 'list';
            case 'Resources':
                return 'check';
            default:
                return null;
        }
    }

    placeDrop(rect) {
        const show = rect && this.dropKind() && this.canEditCell();
        if (!show) {
            if (this.drop) {
                this.drop.hidden = true;
            }

            return;
        }

        if (!this.drop) {
            const drop = html('button', 'mussel-gantt-drop');
            drop.type = 'button';
            drop.tabIndex = -1;
            drop.setAttribute('aria-hidden', 'true');
            drop.addEventListener('pointerdown', e => {
                e.preventDefault();
                e.stopPropagation();
            });
            drop.addEventListener('click', e => {
                e.preventDefault();
                this.toggleDrop();
            });
            this.float().append(drop);
            this.drop = drop;
        }

        this.drop.hidden = false;
        this.drop.style.left = `${Math.round(rect.right - 16)}px`;
        this.drop.style.top = `${Math.round(rect.top)}px`;
        this.drop.style.height = `${Math.round(rect.height)}px`;
    }

    toggleDrop() {
        if (this.popup) {
            this.closePopup();
        } else {
            this.openDrop();
        }
    }

    openDrop() {
        const kind = this.dropKind();
        if (!kind || !this.canEditCell()) {
            return;
        }

        if (this.editState === 'ready') {
            this.beginEdit();
        }

        if (kind === 'calendar') {
            const day = Number(this.activeCell()?.dataset.day ?? this.root.dataset.today);
            this.popup = { kind, day, month: dateParts(day) };
        } else if (kind === 'list') {
            this.showList(true);
            return;
        } else {
            const units = assignedUnits(this.sink.value, this.texts.listSeparators, this.resources);
            this.popup = { kind, items: this.resources, index: 0, units, checked: new Set(this.resources.filter(x => units.has(x.toUpperCase()))) };
        }

        this.renderPopup();
    }

    closePopup() {
        this.popup?.element?.remove();
        this.popup = null;
    }

    renderPopup() {
        const popup = this.popup;
        popup.element?.remove();
        const element = html('div', `mussel-gantt-popup mussel-gantt-popup-${popup.kind}`);
        element.addEventListener('pointerdown', e => e.preventDefault());
        if (popup.kind === 'calendar') {
            this.buildCalendar(element, popup);
        } else {
            element.setAttribute('role', 'listbox');
            popup.items.forEach((item, index) => {
                const option = html('div', 'mussel-gantt-popup-item', item);
                option.setAttribute('role', 'option');
                option.dataset.index = String(index);
                option.classList.toggle('mussel-gantt-popup-focus', index === popup.index);
                if (popup.kind === 'check') {
                    option.setAttribute('aria-checked', popup.checked.has(item) ? 'true' : 'false');
                }

                element.append(option);
            });
            element.addEventListener('click', e => {
                const option = e.target.closest('.mussel-gantt-popup-item');
                if (option) {
                    this.pickItem(Number(option.dataset.index), false);
                }
            });
        }

        this.float().append(element);
        popup.element = element;
        const cell = this.activeCell();
        if (cell) {
            this.placePopup(cell.getBoundingClientRect());
        }
    }

    buildCalendar(element, popup) {
        const { y, m } = popup.month;
        const weekStart = this.state.weekStart ?? 1;
        const head = html('div', 'mussel-gantt-calendar-head');
        const previous = html('button', 'mussel-gantt-calendar-previous', '‹');
        const next = html('button', 'mussel-gantt-calendar-next', '›');
        previous.type = 'button';
        next.type = 'button';
        previous.addEventListener('click', () => this.shiftMonth(-1));
        next.addEventListener('click', () => this.shiftMonth(1));
        head.append(previous, html('span', 'mussel-gantt-calendar-title', formatYearMonth(this.texts.yearMonth, y, m, this.texts)), next);
        const grid = html('div', 'mussel-gantt-calendar-grid');
        for (let i = 0; i < 7; i++) {
            grid.append(html('span', 'mussel-gantt-calendar-weekday', this.texts.dayNames?.[(weekStart + i) % 7] ?? ''));
        }

        const today = Number(this.root.dataset.today);
        for (const day of monthGrid(y, m, weekStart)) {
            const parts = dateParts(day);
            const button = html('button', 'mussel-gantt-calendar-day', String(parts.d));
            button.type = 'button';
            button.dataset.day = String(day);
            button.classList.toggle('mussel-gantt-calendar-other', parts.m !== m);
            button.classList.toggle('mussel-gantt-calendar-off', !this.calendar.isWorking(day));
            button.classList.toggle('mussel-gantt-calendar-today', day === today);
            button.classList.toggle('mussel-gantt-popup-focus', day === popup.day);
            const name = this.calendarInfo?.names?.[day];
            if (name) {
                button.title = name;
            }

            const color = this.calendarInfo?.colors?.[day];
            if (color) {
                button.style.setProperty('--mussel-gantt-day-color', color);
                button.classList.add('mussel-gantt-calendar-colored');
            }

            grid.append(button);
        }

        grid.addEventListener('click', e => {
            const button = e.target.closest('.mussel-gantt-calendar-day');
            if (button) {
                this.pickDay(Number(button.dataset.day), null);
            }
        });
        const footer = html('button', 'mussel-gantt-calendar-today-button', this.texts.todayText ?? '');
        footer.type = 'button';
        footer.addEventListener('click', () => this.pickDay(today, null));
        element.setAttribute('role', 'dialog');
        element.append(head, grid, footer);
    }

    placePopup(rect) {
        const element = this.popup?.element;
        if (!element || !rect) {
            return;
        }

        const height = element.offsetHeight;
        const below = rect.bottom + height <= window.innerHeight;
        element.style.left = `${Math.round(Math.max(0, Math.min(rect.left, window.innerWidth - element.offsetWidth)))}px`;
        element.style.top = `${Math.round(below ? rect.bottom : Math.max(0, rect.top - height))}px`;
    }

    shiftMonth(step) {
        const popup = this.popup;
        const { y, m, d } = dateParts(popup.day);
        const month = (y * 12) + (m - 1) + step;
        const year = Math.floor(month / 12);
        const index = (month % 12) + 1;
        const last = dateParts(dayNumber(year, index + 1, 1) - 1).d;
        popup.day = dayNumber(year, index, Math.min(d, last));
        popup.month = dateParts(popup.day);
        this.renderPopup();
    }

    moveDay(step) {
        const popup = this.popup;
        popup.day += step;
        popup.month = dateParts(popup.day);
        this.renderPopup();
    }

    pickDay(day, then) {
        const time = this.activeCell()?.dataset.time;
        this.sink.value = time ? `${formatEditDate(day, this.texts)} ${time}` : formatEditDate(day, this.texts);
        this.commitEdit(then);
    }

    pickItem(index, move, then) {
        const popup = this.popup;
        if (popup.kind === 'check') {
            const item = popup.items[index];
            if (item === undefined) {
                return;
            }

            if (popup.checked.has(item)) {
                popup.checked.delete(item);
            } else {
                popup.checked.add(item);
            }

            popup.index = index;
            this.sink.value = popup.items.filter(x => popup.checked.has(x)).map(x => x + (popup.units.get(x.toUpperCase()) ?? '')).join(this.texts.listSeparator ?? ',');
            this.renderPopup();
            return;
        }

        const item = popup.items[index];
        if (item !== undefined) {
            this.sink.value = item;
        }

        this.commitEdit(move ? then : null);
    }

    popupKey(e, name) {
        const popup = this.popup;
        if (!popup || !this.isEditing()) {
            return false;
        }

        if (popup.kind === 'calendar') {
            switch (name) {
                case 'ArrowLeft':
                    this.moveDay(-1);
                    return true;
                case 'ArrowRight':
                    this.moveDay(1);
                    return true;
                case 'ArrowUp':
                    this.moveDay(-7);
                    return true;
                case 'ArrowDown':
                    this.moveDay(7);
                    return true;
                case 'PageUp':
                    this.shiftMonth(-1);
                    return true;
                case 'PageDown':
                    this.shiftMonth(1);
                    return true;
                case 'Enter':
                case 'Shift+Enter':
                    this.pickDay(popup.day, () => this.enterMove(name !== 'Enter'));
                    return true;
                case 'Tab':
                case 'Shift+Tab':
                    this.pickDay(popup.day, () => this.tabMove(name !== 'Tab'));
                    return true;
                default:
                    return false;
            }
        }

        switch (name) {
            case 'ArrowUp':
            case 'ArrowDown':
            case 'PageUp':
            case 'PageDown': {
                const step = name === 'ArrowUp' ? -1 : name === 'ArrowDown' ? 1 : name === 'PageUp' ? -8 : 8;
                popup.index = Math.max(0, Math.min(popup.items.length - 1, popup.index + step));
                this.renderPopup();
                return true;
            }

            case 'Space':
                if (popup.kind === 'check') {
                    this.pickItem(popup.index, false);
                    return true;
                }

                return false;
            case 'Enter':
            case 'Shift+Enter':
                if (popup.kind === 'check') {
                    this.commitEdit(() => this.enterMove(name !== 'Enter'));
                } else {
                    this.pickItem(popup.index, true, () => this.enterMove(name !== 'Enter'));
                }

                return true;
            case 'Tab':
            case 'Shift+Tab':
                if (popup.kind === 'check') {
                    this.commitEdit(() => this.tabMove(name !== 'Tab'));
                } else {
                    this.pickItem(popup.index, true, () => this.tabMove(name !== 'Tab'));
                }

                return true;
            default:
                return false;
        }
    }

    visibleDays() {
        const v = this.visible();
        return [v.dayFirst, v.dayLast];
    }

    async exportGantt(options) {
        this.exportCount++;
        const id = this.exportCount;
        const result = await this.buildExport(options);
        if (result.blob) {
            this.exports.set(id, result.blob);
        }

        return JSON.stringify({ id, empty: !result.blob && !result.tooLarge, tooLarge: Boolean(result.tooLarge) });
    }

    takeExport(id) {
        const blob = this.exports.get(id) ?? new Blob([]);
        this.exports.delete(id);
        return blob;
    }

    async buildExport(options) {
        const source = this.root.querySelector(`.mussel-gantt-export[data-export="${options.frame}"] > svg`);
        if (!source) {
            return {};
        }

        const host = html('div');
        host.style.cssText = 'position:absolute;left:-200000px;top:0;width:10px;height:10px;overflow:hidden;opacity:0;pointer-events:none';
        const clone = source.cloneNode(true);
        host.append(clone);
        this.root.append(host);
        try {
            for (const element of clone.querySelectorAll('title')) {
                element.remove();
            }

            for (const element of clone.querySelectorAll(`.${Selected}, .mussel-gantt-dragging`)) {
                element.classList.remove(Selected, 'mussel-gantt-dragging');
            }

            placeBaselines(clone);
            const read = colorReader();
            const families = inlineStyles(clone, read);
            const token = Math.random().toString(36).slice(2);
            let clips = 0;
            const nextId = () => `mussel-gantt-clip-${token}-${clips++}`;
            flattenPatterns(clone, nextId, insetClips(clone, nextId));
            const fonts = options.fonts ? await embedFonts(families, new Map()) : '';
            const width = Number(clone.getAttribute('width'));
            const height = Number(clone.getAttribute('height'));
            const language = this.root.closest('[lang]')?.getAttribute('lang') ?? '';
            if (language !== '') {
                clone.setAttributeNS(XmlNamespace, 'xml:lang', language);
            }

            const defs = clone.querySelector(':scope > defs');
            if (fonts) {
                const style = svg('style');
                style.textContent = fonts;
                defs.prepend(style);
            }

            if (options.background) {
                const ground = svg('rect');
                const paint = exportPaint(getComputedStyle(this.root).backgroundColor, '', read);
                ground.setAttribute('width', String(width));
                ground.setAttribute('height', String(height));
                ground.setAttribute('fill', paint.value);
                if (paint.opacity < 1) {
                    ground.setAttribute('fill-opacity', exportOpacity(paint.opacity));
                }

                defs.after(ground);
            }

            const text = new XMLSerializer().serializeToString(clone);
            if (options.format === 'svg') {
                return { blob: new Blob([text], { type: 'image/svg+xml' }) };
            }

            return await rasterize(text, width, height, options);
        } finally {
            host.remove();
        }
    }

    touchDown(e) {
        this.touches.set(e.pointerId, { x: e.clientX, y: e.clientY });
        const release = () => {
            this.touches.delete(e.pointerId);
            if (this.touches.size < 2) {
                this.endPinch();
            }
        };
        const target = this.scroller;
        try {
            target.setPointerCapture(e.pointerId);
        } catch {
        }

        const move = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            this.touches.set(ev.pointerId, { x: ev.clientX, y: ev.clientY });
            if (this.pinch) {
                this.movePinch();
            }
        };
        const up = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            target.removeEventListener('pointermove', move);
            target.removeEventListener('pointerup', up);
            target.removeEventListener('pointercancel', up);
            release();
        };
        target.addEventListener('pointermove', move);
        target.addEventListener('pointerup', up);
        target.addEventListener('pointercancel', up);
        if (this.touches.size === 2) {
            this.cancelDrag();
            this.startPinch();
            return;
        }

        if (this.touches.size > 2) {
            return;
        }

        this.hideReason();
        const cell = e.target.closest('.mussel-gantt-table .mussel-gantt-cell');
        if (cell && this.reorderPress(cell, e, true)) {
            return;
        }

        if (cell || e.target.closest('.mussel-gantt-table, .mussel-gantt-corner')) {
            this.tablePress(e, cell);
            return;
        }

        const indicator = e.target.closest('.mussel-gantt-indicator');
        if (indicator) {
            this.focus();
            this.startPress(e, true, this.indicatorHit(indicator), false);
            return;
        }

        if (e.target.closest('.mussel-gantt-body, .mussel-gantt-head')) {
            this.focus();
            this.bodyDown(e, true);
        }
    }

    tablePress(e, cell) {
        const start = { x: e.clientX, y: e.clientY };
        const scroll = { top: this.scroller.scrollTop };
        const shift = this.shift;
        let moved = false;
        const target = this.scroller;
        const move = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            const dx = ev.clientX - start.x;
            const dy = ev.clientY - start.y;
            if (!moved && (Math.hypot(dx, dy) > TouchSlop)) {
                moved = true;
            }

            if (moved && !this.pinch) {
                this.setShift(shift - dx);
                this.scroller.scrollTop = scroll.top - dy;
            }
        };
        const up = ev => {
            if (ev.pointerId !== e.pointerId) {
                return;
            }

            target.removeEventListener('pointermove', move);
            target.removeEventListener('pointerup', up);
            target.removeEventListener('pointercancel', up);
            if (!moved && (ev.type === 'pointerup') && cell && !this.pinch && !this.preview) {
                this.focus();
                this.cellDown(cell, ev);
            }
        };
        target.addEventListener('pointermove', move);
        target.addEventListener('pointerup', up);
        target.addEventListener('pointercancel', up);
    }

    startPinch() {
        if (!this.part('body') || this.zoom?.sent) {
            return;
        }

        const [a, b] = [...this.touches.values()];
        const rect = this.scroller.getBoundingClientRect();
        const offset = Math.max(0, ((a.x + b.x) / 2) - rect.left - this.tableWidth());
        if (!this.zoom) {
            this.beginZoom(offset);
        }

        this.pinch = { distance: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)), scale: this.zoom.scale };
    }

    movePinch() {
        if (!this.pinch || !this.zoom || this.zoom.sent) {
            return;
        }

        const [a, b] = [...this.touches.values()];
        const ratio = Math.hypot(a.x - b.x, a.y - b.y) / this.pinch.distance;
        this.scaleZoom(this.zoom.base * this.pinch.scale * ratio);
    }

    endPinch() {
        if (!this.pinch) {
            return;
        }

        this.pinch = null;
        this.settleZoom();
    }

    capture(e, target, move, finish) {
        e.preventDefault();
        target.setPointerCapture(e.pointerId);
        const onMove = ev => move(ev);
        const onUp = ev => {
            cleanup();
            finish(ev.type === 'pointerup');
        };
        const onKey = ev => {
            if (ev.key === 'Escape') {
                cleanup();
                finish(false);
            }
        };
        const cleanup = () => {
            target.removeEventListener('pointermove', onMove);
            target.removeEventListener('pointerup', onUp);
            target.removeEventListener('pointercancel', onUp);
            window.removeEventListener('keydown', onKey, true);
            if (target.hasPointerCapture?.(e.pointerId)) {
                target.releasePointerCapture(e.pointerId);
            }
        };
        target.addEventListener('pointermove', onMove);
        target.addEventListener('pointerup', onUp);
        target.addEventListener('pointercancel', onUp);
        window.addEventListener('keydown', onKey, true);
        return cleanup;
    }

    setLive(name, value, elements, expected, commit) {
        for (const element of elements) {
            element?.style.setProperty(name, value);
        }

        this.live = {
            name,
            expected,
            cleanup: () => {
                for (const element of elements) {
                    element?.style.removeProperty(name);
                }
            },
            commit
        };
    }

    settleLive() {
        const live = this.live;
        if (live && (live.expected === null || this.root.style.getPropertyValue(live.name).trim() === live.expected)) {
            live.cleanup();
            this.live = null;
        }
    }

    settleLiveAfter(answer) {
        const live = this.live;
        answer.then(() => {
            if (this.disposed || (this.live !== live)) {
                return;
            }

            live.cleanup();
            this.live = null;
            this.layout();
            this.placeIndicators();
        });
    }

    dragSplitter(e) {
        const splitter = e.target.closest('.mussel-gantt-splitter');
        const start = this.part('table')?.offsetWidth ?? 0;
        const startX = e.clientX;
        let width = start;
        const max = Math.max(this.options.minTableWidth, this.root.clientWidth - 40);
        const apply = value => {
            const text = `${value}px`;
            for (const element of [this.scroller, this.part('tablebar'), splitter]) {
                element?.style.setProperty('--mussel-gantt-table-width', text);
            }
        };
        this.live?.cleanup();
        this.live = null;
        this.capture(e, splitter, ev => {
            width = Math.round(Math.min(max, Math.max(this.options.minTableWidth, start + ev.clientX - startX)));
            apply(width);
            this.layout();
            this.placeIndicators();
        }, done => {
            const elements = [this.scroller, this.part('tablebar'), splitter];
            if (!done || (width === start)) {
                for (const element of elements) {
                    element?.style.removeProperty('--mussel-gantt-table-width');
                }

                this.layout();
                this.placeIndicators();
                return;
            }

            this.setLive('--mussel-gantt-table-width', `${width}px`, elements, `${width}px`);
            this.settleLiveAfter(this.call('SetTableWidthAsync', width));
            this.request();
        });
    }

    dragColumn(e, handle) {
        const cell = handle.closest('.mussel-gantt-colhead');
        const index = Number(cell.getAttribute('aria-colindex')) - 1;
        const name = `--mussel-gantt-col-${index}`;
        const start = cell.offsetWidth;
        const startX = e.clientX;
        let width = start;
        this.live?.cleanup();
        this.live = null;
        this.capture(e, handle, ev => {
            width = Math.round(Math.max(this.options.minColumnWidth, start + ev.clientX - startX));
            this.scroller.style.setProperty(name, `${width}px`);
            this.layout();
        }, done => {
            if (!done || (width === start)) {
                this.scroller.style.removeProperty(name);
                this.layout();
                return;
            }

            this.setLive(name, `${width}px`, [this.scroller], `${width}px`);
            this.settleLiveAfter(this.call('SetColumnWidthAsync', cell.dataset.col, width));
        });
    }
}

function viewAt(x, y) {
    const root = document.elementFromPoint(x, y)?.closest('.mussel-gantt');
    const view = root ? views.get(root) : null;
    return view?.accepts() ? view : null;
}

function returnGhost(ghost, source, from) {
    const rect = source.isConnected ? source.getBoundingClientRect() : null;
    if (!rect || (rect.width === 0) || (rect.height === 0) || matchMedia('(prefers-reduced-motion: reduce)').matches) {
        ghost.remove();
        return;
    }

    ghost.hidden = false;
    const x = rect.left + (rect.width / 2) - from.x;
    const y = rect.top + (rect.height / 2) - from.y;
    const animation = ghost.animate([{ translate: '0 0' }, { translate: `${x}px ${y}px` }], { duration: ReturnDuration, easing: 'ease-out' });
    const remove = () => ghost.remove();
    animation.onfinish = remove;
    animation.oncancel = remove;
}

function markPen(e) {
    if (e.pointerType === 'pen') {
        e.currentTarget.toggleAttribute('data-pen', e.type === 'pointerenter');
    }
}

class DragSource {
    constructor(element) {
        this.element = element;
        this.carry = null;
        this.stop = null;
        this.armed = false;
        this.onDown = e => this.down(e);
        this.onTouchMove = e => {
            if (this.armed) {
                e.preventDefault();
            }
        };
        element.addEventListener('pointerdown', this.onDown);
        element.addEventListener('touchmove', this.onTouchMove, { passive: false });
        element.addEventListener('pointerenter', markPen);
        element.addEventListener('pointerleave', markPen);
        element.setAttribute('data-attached', '');
    }

    down(event) {
        if (event.button !== 0) {
            return;
        }

        const touch = event.pointerType === 'touch';
        if (!touch) {
            event.preventDefault();
        }

        const start = { x: event.clientX, y: event.clientY };
        let dragging = false;
        let armed = !touch;
        this.armed = armed;
        const timer = touch
            ? setTimeout(() => {
                armed = true;
                this.armed = true;
                this.element.setAttribute('data-armed', '');
            }, LongPress)
            : 0;
        const block = e => e.preventDefault();
        const end = () => {
            clearTimeout(timer);
            this.armed = false;
            this.element.removeAttribute('data-armed');
            if (this.stop === end) {
                this.stop = null;
            }

            window.removeEventListener('pointerdown', second, true);
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            window.removeEventListener('pointercancel', cancel);
            window.removeEventListener('keydown', key, true);
            window.removeEventListener('blur', cancel);
            window.removeEventListener('contextmenu', block, true);
        };
        const cancel = e => {
            if ((e?.pointerId !== undefined) && (e.pointerId !== event.pointerId)) {
                return;
            }

            if (dragging) {
                this.cancel(true);
            }

            end();
        };
        const move = e => {
            if (e.pointerId !== event.pointerId) {
                return;
            }

            if ((e.buttons & 1) === 0) {
                cancel();
                return;
            }

            if (!dragging) {
                const distance = Math.hypot(e.clientX - start.x, e.clientY - start.y);
                if (!armed) {
                    if (distance >= TouchSlop) {
                        end();
                    }

                    return;
                }

                if (distance < (touch ? TouchSlop : DragThreshold)) {
                    return;
                }

                dragging = true;
                this.lift(touch);
            }

            this.move(e.clientX, e.clientY, e.altKey);
        };
        const up = e => {
            if (e.pointerId !== event.pointerId) {
                return;
            }

            if (dragging) {
                this.drop(e.clientX, e.clientY, e.altKey);
            }

            end();
        };
        const key = e => {
            if (e.key === 'Escape') {
                e.preventDefault();
                e.stopPropagation();
                cancel();
            }
        };
        const second = e => {
            if ((e.pointerType === 'touch') && (e.pointerId !== event.pointerId)) {
                cancel();
            }
        };
        this.stop = end;
        window.addEventListener('pointerdown', second, true);
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
        window.addEventListener('pointercancel', cancel);
        window.addEventListener('keydown', key, true);
        window.addEventListener('blur', cancel);
        if (touch) {
            window.addEventListener('contextmenu', block, true);
        }
    }

    lift(touch) {
        const data = this.element.dataset;
        const duration = data.musselDuration === undefined ? null : Number(data.musselDuration);
        const unit = data.musselUnit === undefined ? null : Number(data.musselUnit);
        const name = data.musselName ?? null;
        this.carry = {
            source: this,
            view: null,
            touch,
            value: data.musselValue ?? null,
            name,
            color: data.musselColor ?? null,
            duration: Number.isFinite(duration) ? duration : null,
            unit: [0, 1, 2].includes(unit) ? unit : null,
            ghost: name ? this.ghost(name, data.musselColor) : null,
            x: 0,
            y: 0
        };
    }

    ghost(name, color) {
        const ghost = html('div', 'mussel-gantt-drag-ghost', name);
        ghost.setAttribute('aria-hidden', 'true');
        const style = getComputedStyle(this.element);
        for (const property of GhostNames) {
            ghost.style.setProperty(property, style.getPropertyValue(property));
        }

        ghost.style.setProperty('--mussel-gantt-drag-color', color ?? '');
        document.body.append(ghost);
        return ghost;
    }

    move(x, y, alt) {
        const c = this.carry;
        c.x = x;
        c.y = y;
        const view = viewAt(x, y);
        if (view !== c.view) {
            c.view?.leaveExternal();
            c.view = view;
            view?.enterExternal(c);
        }

        const placed = c.view?.moveExternal(x, y, alt) ?? false;
        if (c.ghost) {
            c.ghost.style.left = `${x}px`;
            c.ghost.style.top = `${y}px`;
            c.ghost.hidden = placed;
        }
    }

    drop(x, y, alt) {
        this.move(x, y, alt);
        const c = this.carry;
        this.carry = null;
        const placed = c.view?.dropExternal() ?? false;
        if (c.ghost) {
            if (placed) {
                c.ghost.remove();
            } else {
                returnGhost(c.ghost, this.element, c);
            }
        }
    }

    cancel(back) {
        const c = this.carry;
        if (!c) {
            return;
        }

        this.carry = null;
        c.view?.leaveExternal();
        if (c.ghost) {
            if (back) {
                returnGhost(c.ghost, this.element, c);
            } else {
                c.ghost.remove();
            }
        }
    }

    lost(view) {
        if (this.carry?.view === view) {
            this.carry.view = null;
            if (this.carry.ghost) {
                this.carry.ghost.hidden = false;
            }
        }
    }

    dispose() {
        this.cancel(false);
        this.stop?.();
        this.element.removeEventListener('pointerdown', this.onDown);
        this.element.removeEventListener('touchmove', this.onTouchMove, { passive: false });
        this.element.removeEventListener('pointerenter', markPen);
        this.element.removeEventListener('pointerleave', markPen);
        this.element.removeAttribute('data-pen');
        this.element.removeAttribute('data-attached');
    }
}
