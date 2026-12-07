// Смета смены: собирает форму, считает через POST /api/estimates/calculate и рисует результат.
(() => {
  'use strict';

  const API = '/api/estimates/calculate';
  const COLORS = {
    norm: '#8C8A82', ot1: '#F5D08A', ot2: '#F5A524', ot3: '#E06A2E',
    brk: '#C9C6BE', extra: '#F3F2EF', none: 'transparent',
  };
  const LINE_COLORS = {
    BaseShift: COLORS.norm, LoadingHalfShift: COLORS.norm,
    Overtime1: COLORS.ot1, Overtime2: COLORS.ot2, Overtime3: COLORS.ot3,
    DoubleTariff: COLORS.none, Cancellation: COLORS.ot3, Break: COLORS.brk,
    LoadingRepresentative: COLORS.extra, GripDelivery: COLORS.extra,
  };
  const SHIFT_CODES = ['BaseShift', 'LoadingHalfShift', 'Overtime1', 'Overtime2', 'Overtime3'];
  const OT_CODES = ['Overtime1', 'Overtime2', 'Overtime3'];
  const MONTHS = ['января', 'февраля', 'марта', 'апреля', 'мая', 'июня', 'июля', 'августа', 'сентября', 'октября', 'ноября', 'декабря'];

  const form = document.getElementById('estimate-form');
  const $ = (id) => document.getElementById(id);
  const el = (tag, cls, text) => {
    const node = document.createElement(tag);
    if (cls) node.className = cls;
    if (text != null) node.textContent = text;
    return node;
  };

  // ---------- форматирование ----------
  const money = (n) => Number(n).toLocaleString('ru-RU', { maximumFractionDigits: 2 });
  const hrs = (n) => String(Math.round(Number(n) * 100) / 100).replace('.', ',');
  const pct = (share) => hrs(share * 100) + '%';
  const two = (n) => String(n).padStart(2, '0');
  const inputValue = (d, h, m) => `${d.getFullYear()}-${two(d.getMonth() + 1)}-${two(d.getDate())}T${two(h)}:${two(m)}`;
  const parts = (s) => /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(s || '');
  const minutes = (s) => { const m = parts(s); return m ? Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4], +m[5]) / 60000 : null; };
  const clock = (s) => { const m = parts(s); return m ? `${+m[4]}:${m[5]}` : ''; };
  const stamp = (s) => { const m = parts(s); return m ? `${+m[3]} ${MONTHS[+m[2] - 1]}, ${clock(s)}` : ''; };

  // ---------- состояние формы ----------
  const groups = () => form.querySelectorAll('div[data-field]');
  const inputs = () => form.querySelectorAll('input[data-field]');

  function read() {
    const s = {};
    groups().forEach((g) => { const on = g.querySelector('.on'); s[g.dataset.field] = on ? on.dataset.value : null; });
    inputs().forEach((i) => { s[i.dataset.field] = i.type === 'checkbox' ? i.checked : i.value; });
    return s;
  }

  function setGroup(group, value) {
    group.querySelectorAll('button[data-value]').forEach((b) => {
      const on = b.dataset.value === value;
      b.classList.toggle('on', on);
      b.setAttribute('aria-pressed', on ? 'true' : 'false');
    });
  }

  function apply(s) {
    groups().forEach((g) => setGroup(g, s[g.dataset.field]));
    inputs().forEach((i) => { if (i.type === 'checkbox') i.checked = s[i.dataset.field]; else i.value = s[i.dataset.field]; });
  }

  function syncVisibility(s) {
    form.querySelector('[data-show="custom"]').hidden = s.rateSource !== 'Custom';
    form.querySelector('[data-show="cancelled"]').hidden = !s.cancelled;
    $('end').disabled = s.cancelled;
  }

  // ---------- запрос ----------
  const num = (v) => (v === '' || v == null ? null : Number(v));

  function validate(s) {
    const errors = [];
    if (!s.roleCode) errors.push('Выберите роль.');
    if (!s.start) errors.push('Укажите время вызова.');
    if (!s.cancelled) {
      if (!s.end) errors.push('Укажите окончание смены.');
      else if (s.start && minutes(s.end) <= minutes(s.start)) errors.push('Окончание смены должно быть позже вызова.');
    }
    if (s.rateSource === 'Custom' && !(num(s.baseShift) > 0)) errors.push('Укажите свою ставку за смену.');
    return errors;
  }

  function toRequest(s) {
    return {
      roleCode: s.roleCode,
      rateSource: s.rateSource,
      customRates: s.rateSource === 'Custom'
        ? {
          baseShift: num(s.baseShift),
          overtime1: num(s.overtime1) ?? 0,
          overtime2: num(s.overtime2) ?? 0,
          overtime3: num(s.overtime3) ?? 0,
          breakRatePerHour: num(s.breakRatePerHour),
        }
        : null,
      shift: {
        kind: s.kind,
        start: s.start,
        end: s.cancelled ? null : s.end,
        lunch: s.lunch,
        isHoliday: s.isHoliday,
        consecutiveDayNumber: parseInt(s.consecutiveDayNumber, 10) || 1,
        previousShiftEnd: s.previousShiftEnd || null,
      },
      cancellation: s.cancelled
        ? { reason: s.reason, noticeHoursBefore: num(s.noticeHoursBefore) ?? 0, crewArrivedOnTime: s.crewArrivedOnTime }
        : null,
      extras: { loadingRepresentative: s.loadingRepresentative, gripDelivery: s.gripDelivery },
    };
  }

  let timer = 0;
  let inflight = null;
  let plain = '';

  function schedule() {
    const s = read();
    syncVisibility(s);
    clearTimeout(timer);
    timer = setTimeout(() => calculate(s), 200);
  }

  async function calculate(s) {
    const errors = validate(s);
    if (errors.length) { renderErrors(errors); return; }

    if (inflight) inflight.abort();
    inflight = new AbortController();
    $('result').setAttribute('aria-busy', 'true');
    try {
      const res = await fetch(API, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
        body: JSON.stringify(toRequest(s)),
        signal: inflight.signal,
      });
      if (res.ok) render(await res.json(), s);
      else if (res.status === 400) renderErrors(problemMessages(await res.json().catch(() => null)));
      else renderErrors(['Сервер не смог посчитать смету. Попробуйте ещё раз.']);
    } catch (e) {
      if (e.name !== 'AbortError') renderErrors(['Нет связи с сервером. Попробуйте ещё раз.']);
    } finally {
      $('result').setAttribute('aria-busy', 'false');
    }
  }

  function problemMessages(problem) {
    const out = [];
    if (problem && problem.errors) Object.values(problem.errors).forEach((list) => out.push(...list));
    return out.length ? out : ['Проверьте параметры смены.'];
  }

  // ---------- подписи ----------
  const kindTitle = (kind) => (kind === 'TechRecce' ? 'Техосмотр' : kind === 'Loading' ? 'Погрузка дольше 4 ч' : 'Смена');

  // Колонка «Сколько»: часы, доля ставки или штуки, по коду строки.
  function quantity(line) {
    const q = Number(line.quantity);
    switch (line.code) {
      case 'Overtime1': case 'Overtime2': case 'Overtime3': case 'Break': return `${hrs(q)} ч`;
      case 'LoadingHalfShift': case 'Cancellation': case 'LoadingRepresentative': return pct(q);
      case 'DoubleTariff': return '';
      default: return hrs(q);
    }
  }

  function terms(r, s) {
    const lines = r.lines;
    const shift = [];
    let firstOt = true;
    lines.filter((l) => SHIFT_CODES.includes(l.code)).forEach((l) => {
      const q = Number(l.quantity);
      if (l.code === 'BaseShift') shift.push({ cap: kindTitle(s.kind).toLowerCase(), val: money(l.unitPrice) });
      else if (l.code === 'LoadingHalfShift') shift.push({ cap: 'погрузка до 4 ч', val: `${pct(q)} от ${money(l.unitPrice)}` });
      else { shift.push({ cap: firstOt ? 'переработка' : '', val: `${hrs(q)} ч по ${money(l.unitPrice)}` }); firstOt = false; }
    });

    const out = [];
    if (shift.length) {
      if (lines.some((l) => l.code === 'DoubleTariff')) out.push({ group: true, items: shift });
      else shift.forEach((t) => out.push({ group: false, items: [t] }));
    }
    lines.forEach((l) => {
      const q = Number(l.quantity);
      let t = null;
      if (l.code === 'Cancellation') t = { cap: 'отмена', val: q === 0 ? '0' : `${pct(q)} от ${money(l.unitPrice)}` };
      else if (l.code === 'Break') t = { cap: 'разрыв', val: `${hrs(q)} ч по ${money(l.unitPrice)}` };
      else if (l.code === 'LoadingRepresentative') t = { cap: 'представитель', val: q === 1 ? money(l.unitPrice) : `${pct(q)} от ${money(l.unitPrice)}` };
      else if (l.code === 'GripDelivery') t = { cap: 'доставка грипа', val: money(l.unitPrice) };
      if (t) out.push({ group: false, items: [t] });
    });
    return out;
  }

  // ---------- отрисовка ----------
  function renderFormula(list) {
    const p = $('formula');
    p.replaceChildren();
    list.forEach((term, i) => {
      if (i > 0) p.append(el('span', 'op', '+'));
      if (term.group) p.append(el('span', null, '('));
      term.items.forEach((item, j) => {
        if (j > 0) p.append(el('span', 'op', '+'));
        if (item.cap) p.append(el('span', 'cap', item.cap));
        p.append(el('b', null, item.val));
      });
      if (term.group) p.append(el('span', null, ')'), el('span', 'twice', 'вдвойне'));
    });
    p.hidden = list.length === 0;
  }

  function renderShift(r, s) {
    const box = $('shift');
    box.hidden = s.cancelled;
    if (s.cancelled) return;

    const norm = Number(r.normHours);
    const worked = Number(r.workedHours);
    const ot = Number(r.overtimeHours);
    const fullNorm = r.shiftPeriod === 'Day' ? 10 : 9;
    const cut = fullNorm - norm;
    const stats = [
      ['Период', r.shiftPeriod === 'Day' ? 'Дневная' : 'Ночная', `вызов в ${clock(s.start)}`],
      ['Норма', `${hrs(norm)} ч`, `${r.shiftPeriod === 'Day' ? 'день' : 'ночь'} ${fullNorm} ч, ${cut > 0 ? `минус ${hrs(cut)} на обед` : 'обед внутри'}`],
      ['Отработано', `${hrs(worked)} ч`, `до ${clock(s.end)}`],
      ['Переработка', `${hrs(ot)} ч`, 'округлено до получаса'],
    ];
    $('stats').replaceChildren(...stats.map(([k, v, n]) => {
      const cell = el('div', 'stat');
      cell.append(el('dt', null, k), el('dd', 'v', v), el('dd', 'n', n));
      return cell;
    }));

    $('start-stamp').textContent = stamp(s.start);
    $('end-stamp').textContent = stamp(s.end);

    const bands = OT_CODES.map((code) => Number((r.lines.find((l) => l.code === code) || { quantity: 0 }).quantity));
    const normPart = Math.min(worked, norm);
    const span = Math.max(norm, normPart + bands[0] + bands[1] + bands[2]) || 1;
    const colors = [COLORS.norm, COLORS.ot1, COLORS.ot2, COLORS.ot3];
    const values = [normPart, ...bands];
    const bar = $('bar');
    bar.setAttribute('aria-label', `Норма ${hrs(norm)} ч, переработка ${hrs(ot)} ч`);
    bar.replaceChildren(...values.map((h, i) => {
      if (h <= 0) return null;
      const seg = el('span');
      seg.style.flex = `0 0 ${(h / span) * 100}%`;
      seg.style.background = colors[i];
      return seg;
    }).filter(Boolean));

    const labels = ['Норма', '1-8 ч', '9-14 ч', 'после 14 ч'];
    $('legend').replaceChildren(...labels.map((label, i) => {
      const item = el('span');
      const sw = el('span', 'sw');
      sw.style.background = colors[i];
      item.append(sw, document.createTextNode(`${label} `), el('b', null, `${hrs(values[i])} ч`));
      return item;
    }));
  }

  function renderLines(r, s) {
    $('lines').replaceChildren(...r.lines.map((line) => {
      const desc = line.description;
      const qty = quantity(line);
      const tr = el('tr');
      const td = el('td');
      const wrap = el('span', 'desc');
      const sw = el('span', 'sw');
      sw.style.background = LINE_COLORS[line.code] || COLORS.none;
      wrap.append(sw, document.createTextNode(desc));
      td.append(wrap);
      const unit = line.code === 'DoubleTariff' ? '' : money(line.unitPrice);
      tr.append(td, el('td', 'r', qty), el('td', 'r', unit), el('td', 'r', money(line.amount)));
      return tr;
    }));
    $('table-box').hidden = r.lines.length === 0;
  }

  const SVG_NS = 'http://www.w3.org/2000/svg';
  function icon(kind) {
    const svg = document.createElementNS(SVG_NS, 'svg');
    svg.setAttribute('width', '16');
    svg.setAttribute('height', '16');
    svg.setAttribute('viewBox', '0 0 16 16');
    svg.setAttribute('fill', 'none');
    svg.setAttribute('stroke', 'currentColor');
    svg.setAttribute('stroke-width', '1.5');
    svg.setAttribute('aria-hidden', 'true');
    const shapes = kind === 'warn'
      ? [['path', { d: 'M8 1.5 15 14H1z' }], ['path', { d: 'M8 6v4M8 11.5v1' }]]
      : [['circle', { cx: '8', cy: '8', r: '6.5' }], ['path', { d: 'M8 7v4.5M8 4.5v1' }]];
    shapes.forEach(([tag, attrs]) => {
      const node = document.createElementNS(SVG_NS, tag);
      Object.entries(attrs).forEach(([k, v]) => node.setAttribute(k, v));
      svg.append(node);
    });
    return svg;
  }

  function renderMessages(warnings, notes) {
    const item = (kind, text) => { const li = el('li', kind); li.append(icon(kind), el('span', null, text)); return li; };
    $('msgs').replaceChildren(...warnings.map((w) => item('warn', w)), ...notes.map((n) => item('note', n)));
  }

  function render(r, s) {
    $('total').textContent = money(r.total);
    $('total-foot').textContent = money(r.total);
    $('role-name').textContent = r.role.name;
    $('source-name').textContent = r.rateSource === 'Custom' ? 'Свои ставки' : 'Ставки профсоюза';
    renderFormula(terms(r, s));
    plain = r.formula || '';
    renderShift(r, s);
    renderLines(r, s);
    renderMessages(r.warnings || [], r.notes || []);
  }

  function renderErrors(messages) {
    $('total').textContent = '0';
    $('total-foot').textContent = '0';
    $('formula').hidden = true;
    $('shift').hidden = true;
    $('table-box').hidden = true;
    plain = '';
    renderMessages(messages, []);
  }

  // ---------- события ----------
  form.addEventListener('click', (e) => {
    const btn = e.target.closest('button[data-value]');
    if (!btn) return;
    setGroup(btn.closest('div[data-field]'), btn.dataset.value);
    schedule();
  });
  form.addEventListener('input', schedule);
  form.addEventListener('change', schedule);
  form.addEventListener('submit', (e) => e.preventDefault());

  const copyBtn = $('copy');
  copyBtn.addEventListener('click', async () => {
    if (!plain) return;
    try {
      await navigator.clipboard.writeText(plain);
      copyBtn.textContent = 'Скопировано';
    } catch {
      copyBtn.textContent = 'Не удалось скопировать';
    }
    setTimeout(() => { copyBtn.textContent = 'Скопировать расчёт'; }, 1600);
  });

  // Начальные значения: сегодня с 9:00 до 20:00.
  const today = new Date();
  $('start').value = inputValue(today, 9, 0);
  $('end').value = inputValue(today, 20, 0);
  const initial = read();

  $('reset').addEventListener('click', () => { apply(initial); schedule(); });

  schedule();
})();
