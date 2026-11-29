// SRPG 데이터 에디터: 게임이 쓰는 JSON(실험 설정, 캐릭터·스킬 DB, 맵)을 브라우저에서 읽고 고쳐 저장한다.
// 빌드 도구 없이 index.html을 바로 열어 쓴다. 형식은 게임 코드(Assets/Scripts/SRPG)의 JsonUtility 스키마를 그대로 따른다.
// 설명: docs/project/web-editor.md
'use strict';
(function () {
  const D = window.SRPG_DEFAULTS;
  if (!D) {
    document.body.textContent = 'defaults.js를 읽지 못했습니다. index.html과 같은 폴더에 defaults.js가 있어야 합니다.';
    return;
  }

  const clone = (o) => JSON.parse(JSON.stringify(o));
  const hasFileApi = typeof window.showOpenFilePicker === 'function';
  const hasDirApi = typeof window.showDirectoryPicker === 'function';

  // ─── 게임 enum (JsonUtility는 enum을 숫자로 쓴다) ────────────────────────────
  const ENUM = {
    skillType: ['액티브', '패시브'],
    trigger: ['사용할 때(OnActivate)', '턴 시작(OnTurnStart)', '공격 적중(OnAttackHit)', '피격(OnTakeDamage)'],
    targetType: ['없음', '자신', '적 하나', '아군 하나', '적 범위', '아군 범위'],
    effectType: ['피해(Damage)', '회복(Heal)', '능력치 증가(BuffStat)', '능력치 감소(DebuffStat)', '안정도 FH(FrozenHeart)', '강타(Cleave)', '전투 태그(ApplyCombatTag)'],
    sightRule: ['시야 무시', '지형만 막음', '지형과 유닛이 막음'],
    weaponClass: ['총기', '근접', '마법'],
    firearmType: ['자동(주무장 따라)', '소총', '권총'],
    stance: ['공격 태세', '방어 태세'],
    facing: ['북', '동', '남', '서'],
    coverEdge: ['북', '동', '남', '서'],
    coverShape: ['직선', '코너', 'U자'],
    interactionEffect: ['없음', '승리 목표'],
  };
  const UNIT_TAGS = [[1, '보스'], [2, '대형'], [4, '패링 사용'], [8, '탱커']];
  const STAT_SUGGESTIONS = [
    ['hp', 'HP'], ['pg', 'PG(자세)'], ['ap', '행동력'], ['rp', '반응력'], ['attackPower', '공격력'],
    ['moveRange', '이동력'], ['attackRange', '사거리'], ['self', '자신(FH 효과)'],
    ['marked', '표식 태그'], ['balanceBroken', '균형 붕괴 태그'], ['killOrder', '사살 지시 태그'],
  ];
  const OWNER_COLORS = ['#2f6fde', '#d64545', '#2e9e5b', '#c99a06'];
  const ownerLabel = (o) => (o === 0 ? '진영 0 (플레이어)' : o === 1 ? '진영 1 (적)' : o < 0 ? '모든 진영' : `진영 ${o}`);
  const CONDITION_LABELS = {
    survive_rounds: 'N라운드 버티기',
    reach_tile: '칸 도달',
    unit_lost: '유닛 상실(보호)',
    hold_point: '거점 유지',
  };

  const builtInSkillIds = new Set(D.skills.skills.map((s) => s.id));
  const builtInUnitIds = new Set(D.units.units.map((u) => u.id));

  // ─── 문서 상태 ─────────────────────────────────────────────────────────────
  const docs = {
    settings: { values: {}, extras: [], name: 'srpg-settings.json', handle: null, dirty: false, source: '기본값', warnings: [] },
    units: { data: clone(D.units), name: 'units.json', handle: null, dirty: false, source: '기본값', sel: 0, filter: '' },
    skills: { data: clone(D.skills), name: 'skills.json', handle: null, dirty: false, source: '기본값', sel: 0, filter: '' },
    maps: [],
  };
  const folders = { settingsDir: null, dataDir: null, mapsDir: null };
  let currentTab = 'settings';
  let currentMap = -1;

  // ─── DOM 도우미 ────────────────────────────────────────────────────────────
  function h(tag, props, ...kids) {
    const el = document.createElement(tag);
    if (props) {
      for (const [k, v] of Object.entries(props)) {
        if (v === null || v === undefined || v === false) continue;
        if (k === 'class') el.className = v;
        else if (k === 'style') el.style.cssText = v;
        else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v);
        else if (k === 'value' || k === 'checked' || k === 'selected' || k === 'disabled') el[k] = v;
        else el.setAttribute(k, v === true ? '' : v);
      }
    }
    for (const c of kids.flat(Infinity)) {
      if (c === null || c === undefined || c === false) continue;
      el.append(c instanceof Node ? c : String(c));
    }
    return el;
  }
  const $ = (sel) => document.querySelector(sel);

  let toastTimer = 0;
  function toast(msg, isError) {
    const el = $('#toast');
    el.textContent = msg;
    el.className = 'toast show' + (isError ? ' err' : '');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { el.className = 'toast'; }, isError ? 6000 : 3000);
  }

  // 입력 칸 묶음. onChange는 값이 바뀔 때마다(입력 중에도) 불린다. 화면 전체를 다시 그리지 않아 입력 포커스가 유지된다.
  function field(label, control, help, wide) {
    return h('div', { class: 'field' + (wide ? ' wide' : '') }, h('label', null, label), control, help ? h('div', { class: 'help' }, help) : null);
  }
  function numInput(obj, key, opts, onChange) {
    opts = opts || {};
    const input = h('input', {
      type: 'number', value: obj[key] ?? 0, step: opts.step ?? 1, min: opts.min, max: opts.max,
      oninput: () => {
        let v = opts.float ? parseFloat(input.value) : parseInt(input.value, 10);
        const bad = Number.isNaN(v) || (opts.min !== undefined && v < opts.min) || (opts.max !== undefined && v > opts.max);
        input.classList.toggle('bad', bad);
        if (Number.isNaN(v)) return;
        obj[key] = v;
        onChange && onChange(v);
      },
    });
    return input;
  }
  function textInput(obj, key, onChange, onCommit) {
    let before = obj[key] ?? '';
    const input = h('input', {
      type: 'text', value: obj[key] ?? '',
      onfocus: () => { before = obj[key] ?? ''; },
      oninput: () => { obj[key] = input.value; onChange && onChange(input.value); },
      onchange: () => { if (onCommit && before !== input.value) onCommit(before, input.value); before = input.value; },
    });
    return input;
  }
  function textArea(obj, key, onChange) {
    const ta = h('textarea', { oninput: () => { obj[key] = ta.value; onChange && onChange(); } });
    ta.value = obj[key] ?? '';
    return ta;
  }
  function selectInput(obj, key, labels, onChange) {
    const sel = h('select', { onchange: () => { obj[key] = parseInt(sel.value, 10); onChange && onChange(); } },
      labels.map((label, i) => h('option', { value: String(i), selected: (obj[key] ?? 0) === i }, `${label}`)));
    return sel;
  }
  function checkInput(obj, key, label, onChange) {
    const cb = h('input', { type: 'checkbox', checked: !!obj[key], onchange: () => { obj[key] = cb.checked; onChange && onChange(); } });
    return h('label', { class: 'check' }, cb, label);
  }
  function toggleSwitch(checked, onChange) {
    const cb = h('input', { type: 'checkbox', checked: !!checked, onchange: () => onChange(cb.checked) });
    return h('label', { class: 'toggle' }, cb, h('span'));
  }

  // ─── 파일 읽기/쓰기 ────────────────────────────────────────────────────────
  async function pickJsonFile() {
    if (hasFileApi) {
      try {
        const [handle] = await window.showOpenFilePicker({ types: [{ description: 'JSON', accept: { 'application/json': ['.json'] } }] });
        const file = await handle.getFile();
        return { text: await file.text(), name: file.name, handle };
      } catch (e) {
        if (e.name === 'AbortError') return null;
        throw e;
      }
    }
    return new Promise((resolve) => {
      const input = $('#file-input');
      input.value = '';
      input.onchange = async () => {
        const file = input.files[0];
        if (!file) return resolve(null);
        resolve({ text: await file.text(), name: file.name, handle: null });
      };
      input.click();
    });
  }

  async function writeHandle(handle, text) {
    if (handle.queryPermission && (await handle.queryPermission({ mode: 'readwrite' })) !== 'granted') {
      if ((await handle.requestPermission({ mode: 'readwrite' })) !== 'granted') throw new Error('쓰기 권한이 없습니다.');
    }
    const w = await handle.createWritable();
    await w.write(text);
    await w.close();
  }

  function download(name, text) {
    const blob = new Blob([text], { type: 'application/json' });
    const a = h('a', { href: URL.createObjectURL(blob), download: name });
    document.body.append(a);
    a.click();
    setTimeout(() => { URL.revokeObjectURL(a.href); a.remove(); }, 1000);
  }

  // 원래 파일이 있으면 덮어쓰고, 연결된 폴더가 있으면 그 폴더에 새로 만들고, 둘 다 없으면 내려받는다.
  async function saveText(doc, text, dir) {
    if (doc.handle) {
      await writeHandle(doc.handle, text);
      return `${doc.name} 저장함`;
    }
    if (dir) {
      doc.handle = await dir.getFileHandle(doc.name, { create: true });
      await writeHandle(doc.handle, text);
      return `${dir.name}/${doc.name} 새로 만듦`;
    }
    download(doc.name, text);
    return `${doc.name} 내려받음(게임 폴더에 넣어 주세요)`;
  }

  async function tryFile(dir, name) {
    try { return await dir.getFileHandle(name); } catch (e) { return null; }
  }
  async function tryDir(dir, name) {
    try { return await dir.getDirectoryHandle(name); } catch (e) { return null; }
  }

  function parseJson(text, name) {
    try {
      return JSON.parse(text.replace(/^﻿/, ''));
    } catch (e) {
      throw new Error(`${name}: JSON 형식 오류(${e.message})`);
    }
  }

  // ─── 실험 설정(srpg-settings.json) ─────────────────────────────────────────
  const SETTINGS_LABELS = {
    enemyAiEnabled: '적 AI',
    'rewind.limit': '되감기 횟수',
    'rewind.perSideInHotseat': '핫시트에서 진영별 되감기',
    'move.mode': '이동 방식',
    'move.movesPerActivation': '활성화당 이동 횟수',
    'move.longRangeMultiplier': '긴 이동 배율',
    'move.endActivationAfterLongMove': '긴 이동 뒤 활성화 종료',
    'fog.enabled': '전장의 안개',
    'fog.sightRange': '시야 거리(칸)',
    'fog.inHotseat': '핫시트에서도 안개',
    'ai.avoidDangerForShooters': '사격 역할은 위험한 칸 피하기',
    'ai.avoidDangerHpPercent': '위험 회피 HP 기준(%)',
    'ai.dangerousTilePenalty': '위험한 칸 감점',
    'combat.parryEnabled': '패링',
    'combat.dodgeEnabled': '회피',
    'combat.dodgeBaseChancePercent': '회피 기준 성공률(%)',
    'combat.directionalBonusEnabled': '측면·후면 공격 추가 피해',
  };
  const SECTION_LABELS = { '': '전투 기본', rewind: '되감기', move: '이동 규칙', fog: '전장의 안개', ai: '적 AI 판단 기준', combat: '전투 반응 규칙' };

  // 템플릿(게임이 처음 쓰는 파일)에서 키·기본값·설명을 읽는다. 게임에 키가 늘면 defaults.js만 다시 만들면 된다.
  const SETTINGS_FIELDS = (() => {
    const t = D.settingsTemplate;
    const list = [];
    const add = (section, key, value, help) => {
      if (section === '' && key === 'version') return;
      list.push({ section, key, path: section ? `${section}.${key}` : key, def: value, help: help || '' });
    };
    for (const [k, v] of Object.entries(t)) {
      if (k.startsWith('_')) continue;
      if (v && typeof v === 'object' && !Array.isArray(v)) {
        for (const [ik, iv] of Object.entries(v)) if (!ik.startsWith('_')) add(k, ik, iv, v['_' + ik]);
      } else {
        add('', k, v, t['_' + k]);
      }
    }
    return list;
  })();

  function resetSettings() {
    const s = docs.settings;
    s.values = {};
    for (const f of SETTINGS_FIELDS) s.values[f.path] = f.def;
    s.extras = [];
    s.warnings = [];
  }
  resetSettings();

  function loadSettingsText(text, name) {
    const obj = parseJson(text, name);
    if (!obj || typeof obj !== 'object' || Array.isArray(obj)) throw new Error(`${name}: 맨 바깥은 { } 객체여야 합니다.`);
    resetSettings();
    const s = docs.settings;
    const sections = new Set(SETTINGS_FIELDS.filter((f) => f.section).map((f) => f.section));
    const byPath = Object.fromEntries(SETTINGS_FIELDS.map((f) => [f.path, f]));
    const read = (path, value, keepAt) => {
      const f = byPath[path];
      if (!f) {
        s.extras.push({ at: keepAt, key: path.split('.').pop(), value });
        s.warnings.push(`${path}: 게임이 모르는 키라 무시됩니다(파일에는 남겨 둡니다).`);
        return;
      }
      if (typeof value !== typeof f.def) {
        s.warnings.push(`${path}: ${typeof f.def === 'boolean' ? 'true/false' : typeof f.def === 'number' ? '숫자' : '문자열'}여야 해서 기본값을 씁니다.`);
        return;
      }
      s.values[path] = value;
    };
    for (const [k, v] of Object.entries(obj)) {
      if (k.startsWith('_') || k === 'version') continue;
      if (sections.has(k) && v && typeof v === 'object' && !Array.isArray(v)) {
        for (const [ik, iv] of Object.entries(v)) if (!ik.startsWith('_')) read(`${k}.${ik}`, iv, k);
      } else {
        read(k, v, '');
      }
    }
    if (obj.version !== undefined && obj.version !== D.settingsTemplate.version)
      s.warnings.push(`version ${obj.version}은(는) 이 에디터가 아는 버전(${D.settingsTemplate.version})과 다릅니다.`);
  }

  // 게임 템플릿과 같은 순서·설명(_키)으로 쓴다. 게임은 이 파일을 경고 없이 읽는다.
  function buildSettingsText() {
    const s = docs.settings;
    const t = D.settingsTemplate;
    const out = {};
    for (const [k, v] of Object.entries(t)) {
      if (k.startsWith('_') || k === 'version') out[k] = v;
      else if (v && typeof v === 'object' && !Array.isArray(v)) {
        const inner = {};
        for (const [ik, iv] of Object.entries(v)) inner[ik] = ik.startsWith('_') ? iv : s.values[`${k}.${ik}`];
        for (const e of s.extras) if (e.at === k) inner[e.key] = e.value;
        out[k] = inner;
      } else out[k] = s.values[k];
    }
    for (const e of s.extras) if (e.at === '' || !(e.at in out)) out[e.key] = e.value;
    return JSON.stringify(out, null, 2) + '\n';
  }

  function settingsLimits(path) {
    return D.settingsLimits[path] || null;
  }

  function renderSettings() {
    const s = docs.settings;
    const root = h('div');
    root.append(fileBar('settings', '실험 설정 파일', '실행 파일 옆(에디터는 프로젝트 루트)의 srpg-settings.json. 게임은 로비에 들어올 때 읽습니다(로비의 "설정 다시 읽기"로 바로 반영).', [
      h('button', { onclick: () => { resetSettings(); markDirty('settings'); renderMain(); } }, '모두 기본값으로'),
    ]));
    if (s.warnings.length) root.append(h('div', { class: 'notice' }, h('b', null, '읽을 때 확인할 점'), h('ul', { class: 'issues' }, s.warnings.map((w) => h('li', null, w)))));

    const bySection = {};
    for (const f of SETTINGS_FIELDS) (bySection[f.section] = bySection[f.section] || []).push(f);
    for (const [section, fields] of Object.entries(bySection)) {
      const panel = h('div', { class: 'panel' }, h('h2', null, SECTION_LABELS[section] || section));
      for (const f of fields) panel.append(settingsRow(f));
      root.append(panel);
    }
    return root;
  }

  function settingsRow(f) {
    const s = docs.settings;
    const row = h('div', { class: 'switch-row' });
    const refreshChanged = () => row.classList.toggle('changed', s.values[f.path] !== f.def);
    const set = (v) => { s.values[f.path] = v; markDirty('settings'); refreshChanged(); };
    let control;
    const v = s.values[f.path];
    if (f.path === 'rewind.limit') {
      const mode = v < 0 ? 'unlimited' : v === 0 ? 'off' : 'count';
      const num = h('input', { type: 'number', min: 1, max: settingsLimits(f.path)?.[1] ?? 99, value: v > 0 ? v : 3, disabled: mode !== 'count',
        oninput: () => { const n = parseInt(num.value, 10); if (n >= 1) set(Math.min(n, settingsLimits(f.path)?.[1] ?? 99)); } });
      const sel = h('select', { onchange: () => {
        num.disabled = sel.value !== 'count';
        set(sel.value === 'unlimited' ? -1 : sel.value === 'off' ? 0 : Math.max(1, parseInt(num.value, 10) || 3));
      } },
      h('option', { value: 'unlimited', selected: mode === 'unlimited' }, '무제한'),
      h('option', { value: 'off', selected: mode === 'off' }, '끔'),
      h('option', { value: 'count', selected: mode === 'count' }, '횟수 지정'));
      control = h('div', { class: 'row' }, sel, num, h('span', { class: 'help' }, '회'));
    } else if (f.path === 'move.mode') {
      const sel = h('select', { onchange: () => set(sel.value) },
        h('option', { value: 'ShortLong', selected: v === 'ShortLong' }, '짧은 이동/긴 이동 (기본)'),
        h('option', { value: 'Legacy', selected: v === 'Legacy' }, '기존(이동력 나눠 쓰기)'));
      control = sel;
    } else if (typeof f.def === 'boolean') {
      control = toggleSwitch(v, set);
    } else if (typeof f.def === 'number') {
      const lim = settingsLimits(f.path);
      const isFloat = f.path === 'move.longRangeMultiplier' || !Number.isInteger(f.def);
      const step = isFloat ? 0.1 : 1;
      const num = h('input', { type: 'number', value: v, step, min: lim?.[0], max: lim?.[1] });
      const range = lim ? h('input', { type: 'range', min: lim[0], max: lim[1], step, value: v }) : null;
      const apply = (raw, from) => {
        let n = isFloat ? parseFloat(raw) : parseInt(raw, 10);
        if (Number.isNaN(n)) return;
        if (lim) n = Math.max(lim[0], Math.min(lim[1], n));
        if (isFloat) n = Math.round(n * 100) / 100;
        if (from !== num) num.value = n;
        if (range && from !== range) range.value = n;
        set(n);
      };
      num.addEventListener('input', () => apply(num.value, num));
      if (range) range.addEventListener('input', () => apply(range.value, range));
      control = h('div', { class: 'row' }, range, num, lim ? h('span', { class: 'help' }, `${lim[0]}~${lim[1]}`) : null);
    } else {
      control = textInput(s.values, f.path, () => set(s.values[f.path]));
    }
    const reset = h('button', { class: 'small', title: `기본값 ${JSON.stringify(f.def)}`, onclick: () => { s.values[f.path] = f.def; markDirty('settings'); renderMain(); } }, '기본값');
    row.append(
      h('div', { class: 'title' }, SETTINGS_LABELS[f.path] || f.path, h('span', { class: 'key' }, f.path)),
      h('div', { class: 'control' }, control, reset),
      h('div', { class: 'help' }, f.help),
    );
    refreshChanged();
    return row;
  }

  // ─── 공통: 파일 막대 ───────────────────────────────────────────────────────
  function fileBar(kind, title, desc, extra) {
    const doc = docs[kind];
    const where = doc.handle ? '원본 파일에 바로 저장' : folderFor(kind) ? `연결한 폴더(${folderFor(kind).name})에 저장` : '저장하면 내려받기';
    return h('div', { class: 'panel' },
      h('h2', null, title),
      h('p', { class: 'desc' }, desc),
      h('div', { class: 'filebar' },
        h('span', { class: 'filename' }, '파일: ', h('b', null, doc.name), ` · 출처: ${doc.source} · ${where} `, doc.dirty ? h('span', { class: 'dirty-mark' }, '· 저장 안 한 변경 있음') : null),
        h('button', { onclick: () => openDoc(kind) }, '파일 열기'),
        h('button', { class: 'primary', onclick: () => saveDoc(kind) }, '저장'),
        h('button', { onclick: () => downloadDoc(kind) }, '내려받기'),
        extra || null,
      ));
  }

  function folderFor(kind) {
    if (kind === 'settings') return folders.settingsDir;
    if (kind === 'units' || kind === 'skills') return folders.dataDir;
    return folders.mapsDir;
  }

  function buildText(kind) {
    if (kind === 'settings') return buildSettingsText();
    if (kind === 'units') return JSON.stringify(normalizeUnitsDb(docs.units.data), null, 4);
    if (kind === 'skills') return JSON.stringify(normalizeSkillsDb(docs.skills.data), null, 4);
    throw new Error(kind);
  }

  async function openDoc(kind) {
    try {
      const f = await pickJsonFile();
      if (!f) return;
      loadDocText(kind, f.text, f.name);
      const doc = docs[kind];
      doc.handle = f.handle;
      doc.name = f.name;
      doc.source = f.handle ? '파일' : '올린 파일';
      doc.dirty = false;
      toast(`${f.name}을(를) 읽었습니다.`);
      renderAll();
    } catch (e) {
      toast(e.message, true);
    }
  }

  function loadDocText(kind, text, name) {
    if (kind === 'settings') return loadSettingsText(text, name);
    const obj = parseJson(text, name);
    if (kind === 'units') {
      if (!Array.isArray(obj.units)) throw new Error(`${name}: units 배열이 없습니다. 캐릭터 DB(units.json)가 맞나요?`);
      docs.units.data = obj;
      docs.units.sel = 0;
    } else if (kind === 'skills') {
      if (!Array.isArray(obj.skills)) throw new Error(`${name}: skills 배열이 없습니다. 스킬 DB(skills.json)가 맞나요?`);
      docs.skills.data = obj;
      docs.skills.sel = 0;
    }
  }

  async function saveDoc(kind) {
    try {
      const msg = await saveText(docs[kind], buildText(kind), folderFor(kind));
      docs[kind].dirty = false;
      if (docs[kind].handle) docs[kind].source = '파일';
      toast(msg);
      renderAll();
    } catch (e) {
      toast(`저장 실패: ${e.message}`, true);
    }
  }

  function downloadDoc(kind) {
    download(docs[kind].name, buildText(kind));
  }

  function markDirty(kind, mapIndex) {
    if (kind === 'map') docs.maps[mapIndex ?? currentMap].dirty = true;
    else docs[kind].dirty = true;
    renderTabs();
    renderStatus();
  }

  // ─── 캐릭터·스킬 공통 목록 ────────────────────────────────────────────────
  function listPanel(opts) {
    const { items, sel, label, sub, badge, onSelect, onAdd, onCopy, onDelete, onMove, filter, onFilter } = opts;
    const f = (filter || '').trim().toLowerCase();
    const filterInput = h('input', { type: 'text', class: 'filter', placeholder: '이름·id 검색', value: filter || '',
      oninput: () => { onFilter(filterInput.value); } });
    const list = h('div', { class: 'items' });
    items.forEach((it, i) => {
      if (f && !(`${label(it)} ${it.id}`.toLowerCase().includes(f))) return;
      list.append(h('div', { class: 'item' + (i === sel ? ' selected' : ''), onclick: () => onSelect(i) },
        h('div', null, h('div', null, label(it) || '(이름 없음)'), h('div', { class: 'sub' }, sub(it))),
        h('div', { class: 'badge' }, badge(it))));
    });
    return h('div', { class: 'list' },
      h('div', { class: 'list-actions' },
        h('button', { class: 'small', onclick: onAdd }, '+ 추가'),
        h('button', { class: 'small', onclick: onCopy, disabled: sel < 0 }, '복제'),
        h('button', { class: 'small', onclick: () => onMove(-1), disabled: sel <= 0 }, '↑'),
        h('button', { class: 'small', onclick: () => onMove(1), disabled: sel < 0 || sel >= items.length - 1 }, '↓'),
        h('button', { class: 'small danger', onclick: onDelete, disabled: sel < 0 }, '삭제')),
      filterInput, list);
  }

  function uniqueId(base, existing) {
    const set = new Set(existing);
    if (!set.has(base)) return base;
    for (let n = 2; ; n++) if (!set.has(`${base}_${n}`)) return `${base}_${n}`;
  }

  function moveItem(arr, i, dir) {
    const j = i + dir;
    if (j < 0 || j >= arr.length) return i;
    [arr[i], arr[j]] = [arr[j], arr[i]];
    return j;
  }

  // ─── 캐릭터(units.json) ────────────────────────────────────────────────────
  const UNIT_DEFAULTS = {
    id: 'new_unit', displayName: '새 캐릭터', moveRange: 4, attackRange: 1, attackPower: 10, maxAmmo: 0, maxHp: 30, maxPg: 18,
    maxActionPoints: 2, maxReactionPoints: 1, speed: 10, weaponClass: 1, firearmType: 0, stance: 0, facing: 2,
    maxAp: 10, maxPosture: 100, skillIds: [], maxSkills: 4, frozenHeart: 0, tags: 0, footprintWidth: 1, footprintHeight: 1,
  };

  function normalizeUnit(u) {
    const out = Object.assign(clone(UNIT_DEFAULTS), u);
    out.skillIds = Array.isArray(out.skillIds) ? out.skillIds.filter((x) => typeof x === 'string') : [];
    if (out.id == null) out.id = '';
    if (out.displayName == null) out.displayName = '';
    return out;
  }
  function normalizeUnitsDb(db) {
    return Object.assign({}, db, { defaultsVersion: db.defaultsVersion ?? D.units.defaultsVersion, units: (db.units || []).map(normalizeUnit) });
  }

  function renderUnits() {
    const doc = docs.units;
    const units = doc.data.units;
    if (doc.sel >= units.length) doc.sel = units.length - 1;
    const root = h('div');
    root.append(fileBar('units', '캐릭터 DB', '게임 데이터 폴더의 SrpData/units.json. 맵 메이커·맵 에디터에서 배치할 때 이 값이 맵에 복사됩니다. 전투는 맵 안에 복사된 값을 쓰므로, 고친 뒤에는 맵 탭의 "캐릭터 DB 값으로 맞추기"로 맵에도 반영하세요.'));
    const left = listPanel({
      items: units, sel: doc.sel, filter: doc.filter,
      label: (u) => u.displayName, sub: (u) => u.id,
      badge: (u) => `${ENUM.weaponClass[u.weaponClass] ?? ''}${builtInUnitIds.has(u.id) ? ' · 기본' : ''}`,
      onFilter: (v) => { doc.filter = v; renderMain(); refocusFilter(); },
      onSelect: (i) => { doc.sel = i; renderMain(); },
      onAdd: () => {
        const u = normalizeUnit({ id: uniqueId('new_unit', units.map((x) => x.id)) });
        units.push(u); doc.sel = units.length - 1; markDirty('units'); renderMain();
      },
      onCopy: () => {
        const u = clone(units[doc.sel]);
        u.id = uniqueId(u.id + '_copy', units.map((x) => x.id)); u.displayName += ' 복사본';
        units.splice(doc.sel + 1, 0, u); doc.sel++; markDirty('units'); renderMain();
      },
      onDelete: () => {
        const u = units[doc.sel];
        if (!confirm(`'${u.displayName}'(${u.id})을(를) 캐릭터 DB에서 지울까요? 맵에 이미 복사된 값은 남습니다.`)) return;
        units.splice(doc.sel, 1); markDirty('units'); renderMain();
      },
      onMove: (d) => { doc.sel = moveItem(units, doc.sel, d); markDirty('units'); renderMain(); },
    });
    const right = doc.sel >= 0 ? unitForm(units[doc.sel]) : h('div', { class: 'panel' }, '캐릭터가 없습니다. "+ 추가"를 누르세요.');
    root.append(h('div', { class: 'split' }, left, right));
    return root;
  }

  function refocusFilter() {
    const input = document.querySelector('.list input.filter');
    if (input) { input.focus(); input.setSelectionRange(input.value.length, input.value.length); }
  }

  function unitForm(u) {
    const dirty = () => markDirty('units');
    const skills = docs.skills.data.skills;
    const skillById = Object.fromEntries(skills.map((s) => [s.id, s]));
    const issues = [];
    if (!u.id) issues.push(['err', 'id가 비어 있습니다.']);
    if (docs.units.data.units.filter((x) => x.id === u.id).length > 1) issues.push(['err', `id '${u.id}'가 겹칩니다. 맵에서 어느 쪽을 쓸지 알 수 없습니다.`]);
    for (const id of u.skillIds) if (!skillById[id]) issues.push(['warn', `스킬 '${id}'가 스킬 DB에 없습니다. 전투에서 빠집니다.`]);
    if (u.maxSkills > 0 && u.skillIds.length > u.maxSkills) issues.push(['warn', `스킬이 ${u.skillIds.length}개인데 최대 ${u.maxSkills}개라 뒤의 ${u.skillIds.length - u.maxSkills}개는 전투에서 빠집니다.`]);

    const n = (key, label, help, opts) => field(label, numInput(u, key, opts || { min: 0 }, dirty), help);
    const chips = h('div', { class: 'skill-picks' });
    const renderChips = () => {
      chips.replaceChildren(...u.skillIds.map((id, i) => h('span', { class: 'chip on' + (skillById[id] ? '' : ' missing') },
        i > 0 ? h('span', { class: 'x', title: '앞으로', onclick: () => { moveItem(u.skillIds, i, -1); dirty(); renderChips(); } }, '◀') : null,
        `${i + 1}. ${skillById[id]?.displayName ?? '(없는 스킬)'} `, h('span', { class: 'sub', style: 'color:#98a2b3' }, id),
        i < u.skillIds.length - 1 ? h('span', { class: 'x', title: '뒤로', onclick: () => { moveItem(u.skillIds, i, 1); dirty(); renderChips(); } }, '▶') : null,
        h('span', { class: 'x', title: '빼기', onclick: () => { u.skillIds.splice(i, 1); dirty(); renderChips(); } }, '✕'))));
      const addSel = h('select', { onchange: () => { if (addSel.value) { u.skillIds.push(addSel.value); dirty(); renderChips(); } } },
        h('option', { value: '' }, '+ 스킬 추가…'),
        skills.filter((s) => !u.skillIds.includes(s.id)).map((s) => h('option', { value: s.id }, `${s.displayName} (${s.id}) · ${ENUM.skillType[s.skillType]}`)));
      chips.append(addSel);
    };
    renderChips();

    const tagBoxes = UNIT_TAGS.map(([bit, label]) => {
      const cb = h('input', { type: 'checkbox', checked: (u.tags & bit) !== 0, onchange: () => { u.tags = cb.checked ? (u.tags | bit) : (u.tags & ~bit); dirty(); } });
      return h('label', { class: 'check' }, cb, label);
    });

    const usedIn = docs.maps.filter((m) => (m.map.placements || []).some((p) => p.templateId === u.id)).map((m) => m.name);

    return h('div', null,
      h('div', { class: 'panel' },
        h('h2', null, u.displayName || '(이름 없음)'),
        builtInUnitIds.has(u.id) ? h('div', { class: 'notice info' }, '내장 기본 캐릭터입니다. 고친 값은 게임의 기본 데이터 버전이 오를 때(개발자가 기본값을 바꿀 때) 기본값으로 되돌아갑니다. 이전 파일은 units.backup-vN.json으로 남습니다. 오래 쓸 캐릭터는 "복제"해서 새 id로 만드세요.') : null,
        issues.length ? h('ul', { class: 'issues' }, issues.map(([k, t]) => h('li', { class: k }, t))) : null,
        h('h3', null, '기본 정보'),
        h('div', { class: 'grid-form' },
          field('id (영문, 맵·조건에서 이 값으로 찾음)', textInput(u, 'id', null, (before, after) => { renameUnitId(before, after); renderMain(); })),
          field('표시 이름', textInput(u, 'displayName', dirty))),
        h('h3', null, '능력치'),
        h('div', { class: 'grid-form' },
          n('maxHp', 'HP', null, { min: 1 }),
          n('maxPg', 'PG(자세)', '0이 되면 그로기.'),
          n('attackPower', '공격력'),
          n('attackRange', '공격 사거리', '1이면 근접.'),
          n('moveRange', '이동력', '짧은 이동 칸 수. 긴 이동은 이동력 × 긴 이동 배율(설정 탭).'),
          n('speed', '속도', '턴 순서와 회피 확률에 쓰입니다.'),
          n('maxActionPoints', '행동력(AP)', '짧은 이동 AP 1, 긴 이동 AP 2.'),
          n('maxReactionPoints', '반응력(RP)', '경계·패링 등 반응 행동에 씁니다.'),
          n('maxAmmo', '최대 탄약', '0이면 총기 기본값을 씁니다.'),
          n('frozenHeart', '시작 안정도(FH)', '오버클럭 자원.')),
        h('h3', null, '무장과 태세'),
        h('div', { class: 'grid-form' },
          field('주무장', selectInput(u, 'weaponClass', ENUM.weaponClass, dirty)),
          field('사격 총기 종류', selectInput(u, 'firearmType', ENUM.firearmType, dirty), '자동이면 주무장이 총기일 때 소총, 아니면 권총(부무장).'),
          field('시작 태세', selectInput(u, 'stance', ENUM.stance, dirty)),
          field('시작 방향', selectInput(u, 'facing', ENUM.facing, dirty))),
        h('h3', null, '크기와 태그'),
        h('div', { class: 'grid-form' },
          n('footprintWidth', '차지 칸(가로)', '대형 유닛은 2 이상.', { min: 1, max: 4 }),
          n('footprintHeight', '차지 칸(세로)', null, { min: 1, max: 4 }),
          field('태그', h('div', { class: 'row' }, tagBoxes), null, true)),
        h('h3', null, '스킬'),
        h('div', { class: 'grid-form' }, n('maxSkills', '최대 스킬 수', '0이면 제한 없음. 넘치는 스킬은 순서상 뒤에서부터 빠집니다.')),
        h('div', { style: 'margin-top:8px' }, chips),
        usedIn.length ? h('p', { class: 'desc', style: 'margin-top:12px' }, `열려 있는 맵 중 이 캐릭터를 배치한 맵: ${usedIn.join(', ')}`) : null));
  }

  // 캐릭터 id를 바꾸면 열려 있는 맵의 배치·템플릿·조건 대상도 같이 바꾼다.
  function renameUnitId(before, after) {
    markDirty('units');
    if (!before || before === after) return;
    let changed = 0;
    docs.maps.forEach((m, i) => {
      let touched = false;
      for (const p of m.map.placements || []) if (p.templateId === before) { p.templateId = after; touched = true; }
      for (const t of m.map.templates || []) if (t.id === before) { t.id = after; touched = true; }
      for (const c of [...(m.map.victory?.conditions || []), ...(m.map.victory?.defeatConditions || [])]) if (c.targetId === before) { c.targetId = after; touched = true; }
      if (touched) { changed++; markDirty('map', i); }
    });
    if (changed) toast(`열려 있는 맵 ${changed}개에서 '${before}'를 '${after}'로 바꿨습니다.`);
  }

  // ─── 스킬(skills.json) ─────────────────────────────────────────────────────
  const SKILL_DEFAULTS = {
    id: 'new_skill', displayName: '새 스킬', description: '', skillType: 0, trigger: 0, targetType: 2, range: 1, areaSize: 0,
    endsActivation: true, cooldown: 0, maxCharges: 0, chargeRecoveryTurns: 0, overclockFrozenHeartCost: 0,
    overclockCooldownReduction: 0, overclockChargeRestore: 0, overclockPowerBonus: 0, isParryable: false,
    requiresParryTelegraph: false, sightRule: 0, effects: [],
  };
  const EFFECT_DEFAULTS = { type: 0, stat: '', value: 0, duration: 0 };

  function normalizeSkill(s) {
    const out = Object.assign(clone(SKILL_DEFAULTS), s);
    out.effects = (Array.isArray(out.effects) ? out.effects : []).map((e) => {
      const ef = Object.assign(clone(EFFECT_DEFAULTS), e);
      if (ef.stat == null) ef.stat = '';
      return ef;
    });
    for (const k of ['id', 'displayName', 'description']) if (out[k] == null) out[k] = '';
    return out;
  }
  function normalizeSkillsDb(db) {
    return Object.assign({}, db, { defaultsVersion: db.defaultsVersion ?? D.skills.defaultsVersion, skills: (db.skills || []).map(normalizeSkill) });
  }

  function renderSkills() {
    const doc = docs.skills;
    const skills = doc.data.skills;
    if (doc.sel >= skills.length) doc.sel = skills.length - 1;
    const root = h('div');
    root.append(fileBar('skills', '스킬 DB', '게임 데이터 폴더의 SrpData/skills.json. 전투는 이 파일의 스킬 값을 바로 씁니다(맵에 복사하지 않음).'));
    const left = listPanel({
      items: skills, sel: doc.sel, filter: doc.filter,
      label: (s) => s.displayName, sub: (s) => s.id,
      badge: (s) => `${ENUM.skillType[s.skillType] ?? ''}${builtInSkillIds.has(s.id) ? ' · 기본' : ''}`,
      onFilter: (v) => { doc.filter = v; renderMain(); refocusFilter(); },
      onSelect: (i) => { doc.sel = i; renderMain(); },
      onAdd: () => {
        skills.push(normalizeSkill({ id: uniqueId('new_skill', skills.map((x) => x.id)) }));
        doc.sel = skills.length - 1; markDirty('skills'); renderMain();
      },
      onCopy: () => {
        const s = clone(skills[doc.sel]);
        s.id = uniqueId(s.id + '_copy', skills.map((x) => x.id)); s.displayName += ' 복사본';
        skills.splice(doc.sel + 1, 0, s); doc.sel++; markDirty('skills'); renderMain();
      },
      onDelete: () => {
        const s = skills[doc.sel];
        const users = docs.units.data.units.filter((u) => u.skillIds.includes(s.id));
        const msg = users.length ? `\n이 스킬을 가진 캐릭터 ${users.length}명(${users.map((u) => u.displayName).join(', ')})에서도 뺍니다.` : '';
        if (!confirm(`'${s.displayName}'(${s.id})을(를) 지울까요?${msg}`)) return;
        for (const u of users) u.skillIds = u.skillIds.filter((x) => x !== s.id);
        if (users.length) markDirty('units');
        skills.splice(doc.sel, 1); markDirty('skills'); renderMain();
      },
      onMove: (d) => { doc.sel = moveItem(skills, doc.sel, d); markDirty('skills'); renderMain(); },
    });
    const right = doc.sel >= 0 ? skillForm(skills[doc.sel]) : h('div', { class: 'panel' }, '스킬이 없습니다. "+ 추가"를 누르세요.');
    root.append(h('div', { class: 'split' }, left, right));
    return root;
  }

  function skillForm(s) {
    const dirty = () => markDirty('skills');
    const n = (key, label, help, opts) => field(label, numInput(s, key, opts || { min: 0 }, dirty), help);
    const issues = [];
    if (!s.id) issues.push(['err', 'id가 비어 있습니다.']);
    if (docs.skills.data.skills.filter((x) => x.id === s.id).length > 1) issues.push(['err', `id '${s.id}'가 겹칩니다.`]);
    if (s.skillType === 0 && s.trigger !== 0) issues.push(['warn', '액티브 스킬은 보통 발동 시점이 "사용할 때"입니다.']);
    if (s.skillType === 1 && s.trigger === 0) issues.push(['warn', '패시브 스킬은 발동 시점(턴 시작/공격 적중/피격)을 골라야 발동합니다.']);
    if (!s.effects.length) issues.push(['warn', '효과가 없습니다.']);

    const effBody = h('tbody');
    const renderEffects = () => {
      effBody.replaceChildren(...s.effects.map((e, i) => {
        const statInput = h('input', { type: 'text', value: e.stat ?? '', list: 'stat-list', oninput: () => { e.stat = statInput.value; dirty(); } });
        return h('tr', null,
          h('td', null, selectInput(e, 'type', ENUM.effectType, dirty)),
          h('td', null, statInput),
          h('td', null, numInput(e, 'value', {}, dirty)),
          h('td', null, numInput(e, 'duration', { min: 0 }, dirty)),
          h('td', null,
            h('button', { class: 'small', onclick: () => { moveItem(s.effects, i, -1); dirty(); renderEffects(); }, disabled: i === 0 }, '↑'),
            h('button', { class: 'small danger', onclick: () => { s.effects.splice(i, 1); dirty(); renderEffects(); } }, '삭제')));
      }));
    };
    renderEffects();
    const users = docs.units.data.units.filter((u) => u.skillIds.includes(s.id));

    return h('div', null,
      h('datalist', { id: 'stat-list' }, STAT_SUGGESTIONS.map(([v, l]) => h('option', { value: v }, l))),
      h('div', { class: 'panel' },
        h('h2', null, s.displayName || '(이름 없음)'),
        builtInSkillIds.has(s.id) ? h('div', { class: 'notice info' }, '내장 기본 스킬입니다. 고친 값은 게임의 기본 데이터 버전이 오를 때 기본값으로 되돌아갑니다(이전 파일은 skills.backup-vN.json으로 남음). 오래 쓸 스킬은 "복제"해서 새 id로 만드세요.') : null,
        issues.length ? h('ul', { class: 'issues' }, issues.map(([k, t]) => h('li', { class: k }, t))) : null,
        h('h3', null, '기본 정보'),
        h('div', { class: 'grid-form' },
          field('id (영문, 캐릭터가 이 값으로 스킬을 가짐)', textInput(s, 'id', null, (before, after) => { renameSkillId(before, after); renderMain(); })),
          field('표시 이름', textInput(s, 'displayName', dirty)),
          field('설명', textArea(s, 'description', dirty), null, true)),
        h('h3', null, '종류와 대상'),
        h('div', { class: 'grid-form' },
          field('종류', selectInput(s, 'skillType', ENUM.skillType, dirty)),
          field('발동 시점', selectInput(s, 'trigger', ENUM.trigger, dirty)),
          field('대상', selectInput(s, 'targetType', ENUM.targetType, dirty)),
          field('시야 규칙', selectInput(s, 'sightRule', ENUM.sightRule, dirty), '대상 칸까지 사선이 통해야 하는지.'),
          n('range', '사거리'),
          n('areaSize', '범위 크기', '범위 스킬의 반경. 0이면 한 칸.')),
        h('h3', null, '사용 제한'),
        h('div', { class: 'grid-form' },
          n('cooldown', '재사용 대기(턴)'),
          n('maxCharges', '최대 충전 수', '0이면 충전 없이 재사용 대기만.'),
          n('chargeRecoveryTurns', '충전 회복(턴)'),
          field('사용 후 활성화 종료', checkInput(s, 'endsActivation', '예', dirty))),
        h('h3', null, '오버클럭'),
        h('div', { class: 'grid-form' },
          n('overclockFrozenHeartCost', 'FH 비용', '0이면 오버클럭 불가.'),
          n('overclockCooldownReduction', '재사용 대기 감소'),
          n('overclockChargeRestore', '충전 회복'),
          n('overclockPowerBonus', '위력 보너스')),
        h('h3', null, '패링'),
        h('div', { class: 'row' },
          checkInput(s, 'isParryable', '패링 가능', dirty),
          checkInput(s, 'requiresParryTelegraph', '패링 예고 필요', dirty)),
        h('h3', null, '효과'),
        h('p', { class: 'desc' }, '대상: 능력치 증감은 hp·pg·ap·rp·attackPower·moveRange·attackRange, 전투 태그는 marked·balanceBroken·killOrder, 안정도는 self. 지속(턴)은 태그·버프에 씁니다.'),
        h('table', { class: 'mini' }, h('thead', null, h('tr', null, h('th', null, '효과'), h('th', null, '대상(stat)'), h('th', null, '수치'), h('th', null, '지속(턴)'), h('th'))), effBody),
        h('button', { class: 'small', style: 'margin-top:6px', onclick: () => { s.effects.push(clone(EFFECT_DEFAULTS)); dirty(); renderEffects(); } }, '+ 효과 추가'),
        h('p', { class: 'desc', style: 'margin-top:12px' }, users.length ? `이 스킬을 가진 캐릭터: ${users.map((u) => u.displayName).join(', ')}` : '이 스킬을 가진 캐릭터가 없습니다(캐릭터 탭에서 추가).')));
  }

  function renameSkillId(before, after) {
    markDirty('skills');
    if (!before || before === after) return;
    let units = 0;
    for (const u of docs.units.data.units) {
      const i = u.skillIds.indexOf(before);
      if (i >= 0) { u.skillIds[i] = after; units++; }
    }
    if (units) markDirty('units');
    docs.maps.forEach((m, mi) => {
      let touched = false;
      const fix = (arr) => { if (!arr) return; const i = arr.indexOf(before); if (i >= 0) { arr[i] = after; touched = true; } };
      fix(m.map.allowedSkillIds);
      for (const p of m.map.placements || []) fix(p.disabledSkillIds);
      for (const t of m.map.templates || []) fix(t.skillIds);
      if (touched) markDirty('map', mi);
    });
    if (units) toast(`캐릭터 ${units}명의 스킬 목록에서도 '${before}'를 '${after}'로 바꿨습니다.`);
  }

  // ─── 맵 ────────────────────────────────────────────────────────────────────
  const mapUi = { tool: 'select', paintTo: null, dragging: false, cell: null, unitId: null, owner: 1, coverStrength: 0, blocksLos: true,
    pointObjective: false, pointOwner: -1, pick: null, cellSize: 40 };

  function emptyMap(name, w, hgt) {
    return normalizeMap({ version: 2, name, width: w, height: hgt, walkable: new Array(w * hgt).fill(true) });
  }

  function normalizeMap(m) {
    const map = Object.assign({ version: 2, name: 'map', width: 8, height: 8, walkable: [], playerOrder: [0, 1], templates: [], placements: [],
      interactionPoints: [], coverObjects: [], coverSegments: [], allowedSkillIds: [], victory: {} }, m);
    map.width = Math.max(1, map.width | 0);
    map.height = Math.max(1, map.height | 0);
    const n = map.width * map.height;
    const w = Array.isArray(map.walkable) ? map.walkable.slice(0, n) : [];
    while (w.length < n) w.push(true);
    map.walkable = w.map((x) => x !== false);
    if (map.name == null) map.name = '';
    for (const k of ['playerOrder', 'templates', 'placements', 'interactionPoints', 'coverObjects', 'coverSegments', 'allowedSkillIds'])
      if (!Array.isArray(map[k])) map[k] = [];
    map.templates = map.templates.map(normalizeUnit);
    map.placements = map.placements.map((p) => Object.assign({ templateId: '', owner: 0, x: 0, y: 0, footprint: [], disabledSkillIds: [], isCommander: false }, p,
      { footprint: Array.isArray(p.footprint) ? p.footprint : [], disabledSkillIds: Array.isArray(p.disabledSkillIds) ? p.disabledSkillIds : [] }));
    map.interactionPoints = map.interactionPoints.map((p) => Object.assign({ id: '', displayName: 'Interaction', x: 0, y: 0, owner: -1, requiredOwner: -1, singleUse: true, activated: false, effect: 0 }, p));
    map.coverObjects = map.coverObjects.map((c) => Object.assign({ x: 0, y: 0, coverDef: 2, coverGrd: 1, blocksLineOfSight: true, visualKey: 'ruin' }, c));
    map.coverSegments = map.coverSegments.map((c) => Object.assign({ x: 0, y: 0, edge: 0, shape: 0, coverDef: 0, coverGrd: 0, blocksLineOfSight: false }, c));
    const v = Object.assign({ commanderKill: false, interactionObjective: false, conditions: [], defeatConditions: [] }, map.victory || {});
    const cond = (c) => Object.assign({ type: 'survive_rounds', owner: -1, value: 0, targetId: '', x: 0, y: 0, radius: 0 }, c, { targetId: c.targetId ?? '' });
    v.conditions = (Array.isArray(v.conditions) ? v.conditions : []).map(cond);
    v.defeatConditions = (Array.isArray(v.defeatConditions) ? v.defeatConditions : []).map(cond);
    map.victory = v;
    return map;
  }

  function addMapDoc(map, name, handle, source) {
    mapUi.pick = null;
    docs.maps.push({ map: normalizeMap(map), name: (name || map.name || 'map').replace(/\.json$/i, '') + '.json', handle: handle || null, dirty: false, source });
    currentMap = docs.maps.length - 1;
  }

  const inBounds = (map, x, y) => x >= 0 && y >= 0 && x < map.width && y < map.height;
  const idx = (map, x, y) => y * map.width + x;

  // 배치에 차지 칸(footprint)이 없으면 게임(SrpBattleState.CreateUnitFromTemplate)처럼 템플릿의 가로·세로 크기로 정한다.
  function placementCells(map, p) {
    let offs = p.footprint && p.footprint.length ? p.footprint : footprintFor(templateFor(map, p.templateId));
    if (!offs.length) offs = [{ dx: 0, dy: 0 }];
    return offs.map((o) => [p.x + (o.dx | 0), p.y + (o.dy | 0)]);
  }
  function placementAt(map, x, y) {
    return map.placements.findIndex((p) => placementCells(map, p).some(([cx, cy]) => cx === x && cy === y));
  }
  function templateFor(map, id) {
    return map.templates.find((t) => t.id === id) || docs.units.data.units.find((u) => u.id === id) || null;
  }
  function footprintFor(t) {
    const fw = Math.max(1, t?.footprintWidth | 0), fh = Math.max(1, t?.footprintHeight | 0);
    const out = [];
    if (fw > 1 || fh > 1) for (let fy = 0; fy < fh; fy++) for (let fx = 0; fx < fw; fx++) out.push({ dx: fx, dy: fy });
    return out;
  }

  function resizeMap(map, w, hgt) {
    const old = map.walkable, ow = map.width, oh = map.height;
    const next = new Array(w * hgt).fill(true);
    for (let y = 0; y < Math.min(oh, hgt); y++) for (let x = 0; x < Math.min(ow, w); x++) next[y * w + x] = old[y * ow + x];
    map.width = w; map.height = hgt; map.walkable = next;
    let removed = 0;
    const keep = (arr, test) => { const before = arr.length; const out = arr.filter(test); removed += before - out.length; return out; };
    map.placements = keep(map.placements, (p) => placementCells(map, p).every(([x, y]) => inBounds(map, x, y)));
    map.interactionPoints = keep(map.interactionPoints, (p) => inBounds(map, p.x, p.y));
    map.coverObjects = keep(map.coverObjects, (c) => inBounds(map, c.x, c.y));
    map.coverSegments = keep(map.coverSegments, (c) => inBounds(map, c.x, c.y));
    return removed;
  }

  function buildMapText(m) {
    const map = normalizeMap(clone(m.map));
    return JSON.stringify(map, null, 4);
  }

  function mapIssues(map) {
    const out = [];
    const unitsDb = Object.fromEntries(docs.units.data.units.map((u) => [u.id, u]));
    const skillIds = new Set(docs.skills.data.skills.map((s) => s.id));
    const templateIds = new Set(map.templates.map((t) => t.id));
    const occupied = {};
    const owners = new Set();
    map.placements.forEach((p) => {
      owners.add(p.owner);
      const name = templateFor(map, p.templateId)?.displayName || p.templateId;
      if (!templateIds.has(p.templateId)) out.push(['err', `(${p.x},${p.y}) ${name}: 맵 안에 '${p.templateId}' 유닛 템플릿이 없어 전투에서 빠집니다. "캐릭터 DB 값으로 맞추기"를 누르세요.`]);
      for (const [x, y] of placementCells(map, p)) {
        if (!inBounds(map, x, y)) out.push(['err', `${name}: 맵 밖(${x},${y})에 걸칩니다.`]);
        else if (!map.walkable[idx(map, x, y)]) out.push(['warn', `${name}: 이동 불가 칸(${x},${y})에 서 있습니다.`]);
        const key = `${x},${y}`;
        if (occupied[key]) out.push(['warn', `(${x},${y})에 유닛이 겹칩니다: ${occupied[key]}, ${name}`]);
        occupied[key] = name;
      }
    });
    for (const o of map.playerOrder) if (!owners.has(o)) out.push(['warn', `${ownerLabel(o)}에 배치된 유닛이 없습니다. 시작하자마자 끝날 수 있습니다.`]);
    const stale = map.templates.filter((t) => unitsDb[t.id] && JSON.stringify(normalizeUnit(unitsDb[t.id])) !== JSON.stringify(normalizeUnit(t)));
    if (stale.length) out.push(['warn', `맵 안의 유닛 값이 캐릭터 DB와 다릅니다: ${stale.map((t) => t.displayName || t.id).join(', ')}. 전투는 맵 안의 값을 씁니다(프리셋은 일부러 맵 전용 수치를 쓰기도 합니다).`]);
    for (const t of map.templates) for (const s of t.skillIds) if (!skillIds.has(s)) out.push(['warn', `${t.displayName || t.id}의 스킬 '${s}'가 스킬 DB에 없습니다.`]);
    const v = map.victory;
    if (v.commanderKill && !map.placements.some((p) => p.isCommander)) out.push(['warn', '지휘관 처치 승리가 켜져 있지만 지휘관으로 표시한 유닛이 없습니다.']);
    if (v.interactionObjective && !map.interactionPoints.some((p) => p.effect === 1)) out.push(['warn', '목표 확보 승리가 켜져 있지만 "승리 목표" 효과가 있는 상호작용 지점이 없습니다.']);
    const checkCond = (c, label) => {
      if (!D.victoryConditionTypes.includes(c.type)) out.push(['warn', `${label}: '${c.type}'는 게임이 모르는 조건이라 판정에서 빠집니다.`]);
      if ((c.type === 'reach_tile' || c.type === 'hold_point') && !inBounds(map, c.x, c.y)) out.push(['err', `${label}: 대상 칸(${c.x},${c.y})이 맵 밖입니다.`]);
      if (c.type === 'unit_lost' && !c.targetId) out.push(['err', `${label}: 유닛 상실은 대상을 지휘관이나 특정 유닛으로 정해야 합니다.`]);
      if ((c.type === 'reach_tile' || c.type === 'unit_lost') && c.targetId && c.targetId !== 'commander' && !map.placements.some((p) => p.templateId === c.targetId))
        out.push(['warn', `${label}: 대상 유닛 '${c.targetId}'가 맵에 배치되어 있지 않습니다.`]);
      if ((c.type === 'survive_rounds' || c.type === 'hold_point') && c.value < 1) out.push(['warn', `${label}: 라운드 수가 1 이상이어야 합니다.`]);
    };
    v.conditions.forEach((c, i) => checkCond(c, `승리 조건 ${i + 1}`));
    v.defeatConditions.forEach((c, i) => checkCond(c, `패배 조건 ${i + 1}`));
    return out;
  }

  function renderMaps() {
    const root = h('div');
    const loaded = docs.maps;
    const presetSel = h('select', { onchange: () => { mapUi.preset = parseInt(presetSel.value, 10); } },
      D.maps.map((p, i) => h('option', { value: String(i), selected: i === (mapUi.preset || 0) }, `${p.map.name} (${p.map.width}×${p.map.height})`)));
    root.append(h('div', { class: 'panel' },
      h('h2', null, '맵'),
      h('p', { class: 'desc' }, '게임 데이터 폴더의 SrpMaps/*.json. 여기 저장한 맵은 게임 로비의 맵 목록에 파일 이름으로 나옵니다. 내장 프리셋은 게임 코드 안에 있어 직접 바꿀 수 없으니, 복사해서 새 맵으로 저장하세요.'),
      h('div', { class: 'filebar' },
        h('span', null, '열린 맵: '),
        loaded.length ? h('select', { onchange: (e) => { currentMap = parseInt(e.target.value, 10); mapUi.cell = null; mapUi.pick = null; renderMain(); } },
          loaded.map((m, i) => h('option', { value: String(i), selected: i === currentMap }, `${m.name}${m.dirty ? ' *' : ''}`))) : h('span', { class: 'filename' }, '(없음)'),
        h('span', { style: 'flex:1' }),
        h('button', { onclick: openMapFile }, '맵 파일 열기'),
        presetSel,
        h('button', { onclick: () => {
          const p = D.maps[parseInt(presetSel.value, 10)];
          const m = clone(p.map);
          m.name = uniqueId(m.name + '_edit', docs.maps.map((x) => x.name.replace(/\.json$/, '')));
          addMapDoc(m, m.name, null, `프리셋 ${p.preset} 복사`);
          docs.maps[currentMap].dirty = true;
          mapUi.cell = null; renderAll();
        } }, '프리셋 복사해서 새 맵'),
        h('button', { onclick: () => {
          const name = uniqueId('new_map', docs.maps.map((x) => x.name.replace(/\.json$/, '')));
          addMapDoc(emptyMap(name, 10, 8), name, null, '새 맵');
          docs.maps[currentMap].dirty = true;
          mapUi.cell = null; renderAll();
        } }, '빈 맵'))));

    if (currentMap < 0 || !loaded[currentMap]) {
      root.append(h('div', { class: 'panel' }, h('p', { class: 'desc' }, '맵을 열거나 새로 만드세요. "폴더 열기"로 게임 데이터 폴더를 고르면 SrpMaps 안의 맵을 모두 불러옵니다.')));
      return root;
    }
    const m = loaded[currentMap];
    const map = m.map;
    const dirty = () => markDirty('map');

    // 맵 속성
    const wIn = h('input', { type: 'number', min: 3, max: 64, value: map.width });
    const hIn = h('input', { type: 'number', min: 3, max: 64, value: map.height });
    const fileIn = h('input', { type: 'text', value: m.name.replace(/\.json$/, ''), style: 'width:200px',
      onchange: () => {
        const v = fileIn.value.trim().replace(/\.json$/i, '') || 'map';
        if (v + '.json' !== m.name) { m.name = v + '.json'; m.handle = null; dirty(); renderAll(); }
      } });
    const orderIn = h('input', { type: 'text', value: map.playerOrder.join(', '), style: 'width:90px',
      oninput: () => { const arr = orderIn.value.split(/[\s,]+/).filter(Boolean).map((x) => parseInt(x, 10)).filter((x) => !Number.isNaN(x)); if (arr.length) { map.playerOrder = arr; dirty(); } } });
    root.append(h('div', { class: 'panel' },
      h('div', { class: 'filebar' },
        h('span', { class: 'filename' }, '파일: ', h('b', null, m.name), ` · 출처: ${m.source} · `,
          m.handle ? '원본 파일에 바로 저장' : folders.mapsDir ? `연결한 폴더(${folders.mapsDir.name})에 저장` : '저장하면 내려받기',
          m.dirty ? h('span', { class: 'dirty-mark' }, ' · 저장 안 한 변경 있음') : null),
        h('button', { class: 'primary', onclick: () => saveMap(currentMap) }, '저장'),
        h('button', { onclick: () => download(m.name, buildMapText(m)) }, '내려받기'),
        h('button', { class: 'danger', onclick: () => {
          if (m.dirty && !confirm(`${m.name}에 저장 안 한 변경이 있습니다. 닫을까요?`)) return;
          mapUi.pick = null;
          docs.maps.splice(currentMap, 1); currentMap = Math.min(currentMap, docs.maps.length - 1); renderAll();
        } }, '닫기')),
      h('div', { class: 'row' },
        h('label', null, '파일 이름'), fileIn,
        h('label', null, '맵 이름'), (() => { const t = textInput(map, 'name', dirty); t.style.width = '200px'; return t; })(),
        h('label', null, '크기'), wIn, '×', hIn,
        h('button', { onclick: () => {
          const w = parseInt(wIn.value, 10), hh = parseInt(hIn.value, 10);
          if (!(w >= 3 && w <= 64 && hh >= 3 && hh <= 64)) return toast('크기는 3~64칸입니다.', true);
          if (w === map.width && hh === map.height) return;
          const removed = resizeMap(map, w, hh);
          dirty(); renderMain();
          toast(`맵 크기를 ${w}×${hh}로 바꿨습니다.${removed ? ` 맵 밖으로 나간 것 ${removed}개를 지웠습니다.` : ''}`);
        } }, '크기 적용'),
        h('label', { title: '턴을 도는 진영 순서' }, '진영 순서'), orderIn)));

    // 도구 막대
    const tools = [
      ['select', '선택·정보'], ['terrain', '지형(이동 가능/불가)'], ['cover', '엄폐물'], ['wall', '엄폐 벽(칸 가장자리)'],
      ['unit', '유닛 배치'], ['point', '상호작용 지점'], ['erase', '지우개'],
    ];
    const unitsDb = docs.units.data.units;
    const mapOnly = map.templates.filter((t) => !unitsDb.some((u) => u.id === t.id));
    const placeable = [...unitsDb, ...mapOnly];
    if (!mapUi.unitId || !placeable.some((u) => u.id === mapUi.unitId)) mapUi.unitId = placeable[0]?.id ?? null;
    const toolOptions = h('div', { class: 'row', style: 'margin-top:6px' });
    const renderToolOptions = () => {
      toolOptions.replaceChildren();
      if (mapUi.tool === 'unit') {
        const unitSel = h('select', { onchange: () => { mapUi.unitId = unitSel.value; } },
          h('optgroup', { label: '캐릭터 DB' }, unitsDb.map((u) => h('option', { value: u.id, selected: u.id === mapUi.unitId }, `${u.displayName} (${u.id})`))),
          mapOnly.length ? h('optgroup', { label: '이 맵 전용' }, mapOnly.map((u) => h('option', { value: u.id, selected: u.id === mapUi.unitId }, `${u.displayName} (${u.id})`))) : null);
        const ownerSel = h('select', { onchange: () => { mapUi.owner = parseInt(ownerSel.value, 10); } },
          [0, 1, 2, 3].map((o) => h('option', { value: String(o), selected: o === mapUi.owner }, ownerLabel(o))));
        toolOptions.append('배치할 캐릭터', unitSel, '진영', ownerSel, h('span', { class: 'help' }, '빈 칸을 누르면 놓고, 유닛을 누르면 뺍니다.'));
      } else if (mapUi.tool === 'cover' || mapUi.tool === 'wall') {
        const strSel = h('select', { onchange: () => { mapUi.coverStrength = parseInt(strSel.value, 10); } },
          [['기본', 0], ['약(1/1)', 1], ['강(3/2)', 2]].map(([l, v]) => h('option', { value: String(v), selected: v === mapUi.coverStrength }, l)));
        const los = h('input', { type: 'checkbox', checked: mapUi.blocksLos, onchange: () => { mapUi.blocksLos = los.checked; } });
        toolOptions.append('강도', strSel, h('label', { class: 'check' }, los, '시야 차단'),
          h('span', { class: 'help' }, mapUi.tool === 'wall' ? '칸의 가장자리 쪽을 누르면 그 변에 벽을 놓거나 뺍니다.' : '누르면 놓거나 뺍니다. 기본 강도는 2/1.'));
      } else if (mapUi.tool === 'point') {
        const obj = h('input', { type: 'checkbox', checked: mapUi.pointObjective, onchange: () => { mapUi.pointObjective = obj.checked; } });
        const ownerSel = h('select', { onchange: () => { mapUi.pointOwner = parseInt(ownerSel.value, 10); } },
          [-1, 0, 1].map((o) => h('option', { value: String(o), selected: o === mapUi.pointOwner }, ownerLabel(o))));
        toolOptions.append(h('label', { class: 'check' }, obj, '승리 목표'), '쓸 수 있는 진영', ownerSel);
      } else if (mapUi.tool === 'terrain') {
        toolOptions.append(h('span', { class: 'help' }, '누르거나 끌어서 칠합니다. 처음 누른 칸의 반대 상태로 칠해집니다.'));
      } else if (mapUi.tool === 'erase') {
        toolOptions.append(h('span', { class: 'help' }, '칸의 유닛·엄폐물·엄폐 벽·상호작용 지점을 모두 지웁니다(지형은 그대로).'));
      } else {
        toolOptions.append(h('span', { class: 'help' }, '칸을 누르면 오른쪽에 그 칸의 내용이 나오고 값을 고칠 수 있습니다.'));
      }
    };
    renderToolOptions();
    const toolbar = h('div', { class: 'toolbar' }, tools.map(([id, label]) =>
      h('button', { class: mapUi.tool === id ? 'active' : '', onclick: (e) => {
        mapUi.tool = id; mapUi.pick = null;
        toolbar.querySelectorAll('button').forEach((b) => b.classList.remove('active'));
        e.target.classList.add('active');
        renderToolOptions();
      } }, label)));

    const canvas = h('canvas', { id: 'map-canvas' });
    const side = h('div', { class: 'side' });
    const left = h('div', { class: 'panel' }, toolbar, toolOptions,
      h('div', { class: 'canvas-wrap', style: 'margin-top:8px' }, canvas),
      h('div', { class: 'legend' },
        h('span', null, h('i', { style: 'background:#f7f3e8;border:1px solid #ccc' }), '이동 가능'),
        h('span', null, h('i', { style: 'background:#4a4f5a' }), '이동 불가'),
        h('span', null, h('i', { style: 'background:#8a6a43' }), '엄폐물'),
        h('span', null, h('i', { style: 'background:#e07b00' }), '엄폐 벽'),
        h('span', null, h('i', { style: `background:${OWNER_COLORS[0]};border-radius:50%` }), '진영 0'),
        h('span', null, h('i', { style: `background:${OWNER_COLORS[1]};border-radius:50%` }), '진영 1'),
        h('span', null, h('i', { style: 'background:#f2c94c;transform:rotate(45deg)' }), '상호작용(★ 승리 목표)'),
        h('span', null, '굵은 테두리 = 지휘관, 점선 = 조건 칸·거점. 위쪽이 북(y 큰 쪽)')));
    root.append(h('div', { class: 'map-layout' }, left, h('div', { class: 'panel' }, side)));

    const ctx = { map, canvas, side, dirty, m };
    mapCtx = ctx;
    setupCanvas(ctx);
    drawMap();
    renderMapSide();
    return root;
  }

  let mapCtx = null;

  async function openMapFile() {
    try {
      const f = await pickJsonFile();
      if (!f) return;
      const obj = parseJson(f.text, f.name);
      if (!Array.isArray(obj.walkable) || !obj.width) throw new Error(`${f.name}: 맵 파일이 아닙니다(width·walkable 없음).`);
      addMapDoc(obj, f.name, f.handle, f.handle ? '파일' : '올린 파일');
      mapUi.cell = null;
      renderAll();
    } catch (e) {
      toast(e.message, true);
    }
  }

  async function saveMap(i) {
    const m = docs.maps[i];
    try {
      const msg = await saveText(m, buildMapText(m), folders.mapsDir);
      m.dirty = false;
      if (m.handle) m.source = '파일';
      toast(msg);
      renderAll();
    } catch (e) {
      toast(`저장 실패: ${e.message}`, true);
    }
  }

  // ── 맵 캔버스 ──
  const PAD = 22;
  function setupCanvas(ctx) {
    const { map, canvas } = ctx;
    mapUi.cellSize = Math.max(22, Math.min(56, Math.floor(820 / Math.max(map.width, map.height))));
    const cs = mapUi.cellSize;
    const dpr = window.devicePixelRatio || 1;
    const W = PAD + map.width * cs + 4, H = PAD + map.height * cs + 4;
    canvas.width = W * dpr; canvas.height = H * dpr;
    canvas.style.width = W + 'px'; canvas.style.height = H + 'px';
    canvas.getContext('2d').setTransform(dpr, 0, 0, dpr, 0, 0);

    const cellFromEvent = (e) => {
      const r = canvas.getBoundingClientRect();
      const px = e.clientX - r.left - PAD, py = e.clientY - r.top;
      const cx = Math.floor(px / cs), row = Math.floor(py / cs);
      const y = map.height - 1 - row;
      if (cx < 0 || row < 0 || cx >= map.width || row >= map.height) return null;
      return { x: cx, y, offX: (px - cx * cs) / cs - 0.5, offY: -((py - row * cs) / cs - 0.5) };
    };
    canvas.addEventListener('mousedown', (e) => {
      const c = cellFromEvent(e);
      if (!c) return;
      mapUi.dragging = true;
      applyTool(ctx, c, true);
    });
    canvas.addEventListener('mousemove', (e) => {
      if (!mapUi.dragging || mapUi.tool !== 'terrain') return;
      const c = cellFromEvent(e);
      if (c) applyTool(ctx, c, false);
    });
    window.addEventListener('mouseup', () => {
      if (mapUi.dragging && mapUi.tool === 'terrain' && mapCtx === ctx) renderMapSide();
      mapUi.dragging = false; mapUi.paintTo = null;
    });
  }

  function applyTool(ctx, c, first) {
    const { map, dirty } = ctx;
    const { x, y } = c;
    if (mapUi.pick && mapUi.pick.doc !== ctx.m) mapUi.pick = null;
    if (mapUi.pick) {
      mapUi.pick.target.x = x; mapUi.pick.target.y = y;
      mapUi.pick = null; dirty(); mapUi.dragging = false; drawMap(); renderMapSide();
      return;
    }
    mapUi.cell = { x, y };
    const i = idx(map, x, y);
    switch (mapUi.tool) {
      case 'terrain':
        if (first) mapUi.paintTo = !map.walkable[i];
        if (map.walkable[i] !== mapUi.paintTo) { map.walkable[i] = mapUi.paintTo; dirty(); }
        drawMap();
        return;
      case 'cover': {
        const k = map.coverObjects.findIndex((o) => o.x === x && o.y === y);
        if (k >= 0) map.coverObjects.splice(k, 1);
        else {
          const [def, grd] = mapUi.coverStrength === 1 ? [1, 1] : mapUi.coverStrength === 2 ? [3, 2] : [2, 1];
          map.coverObjects.push({ x, y, coverDef: def, coverGrd: grd, blocksLineOfSight: mapUi.blocksLos, visualKey: 'ruin' });
        }
        dirty(); break;
      }
      case 'wall': {
        const ax = Math.abs(c.offX), ay = Math.abs(c.offY);
        const edge = ax >= ay ? (c.offX >= 0 ? 1 : 3) : (c.offY >= 0 ? 0 : 2);
        const k = map.coverSegments.findIndex((s) => s.x === x && s.y === y && s.edge === edge);
        if (k >= 0) map.coverSegments.splice(k, 1);
        else {
          const [def, grd] = mapUi.coverStrength === 1 ? [1, 1] : mapUi.coverStrength === 2 ? [3, 2] : [0, 0];
          map.coverSegments.push({ x, y, edge, shape: 0, coverDef: def, coverGrd: grd, blocksLineOfSight: mapUi.blocksLos });
        }
        dirty(); break;
      }
      case 'unit': {
        const k = placementAt(map, x, y);
        if (k >= 0) { map.placements.splice(k, 1); dirty(); break; }
        const t = docs.units.data.units.find((u) => u.id === mapUi.unitId) || map.templates.find((u) => u.id === mapUi.unitId);
        if (!t) { toast('배치할 캐릭터가 없습니다. 캐릭터 탭에서 먼저 만드세요.', true); break; }
        const p = { templateId: t.id, owner: mapUi.owner, x, y, footprint: footprintFor(t), disabledSkillIds: [], isCommander: false };
        const cells = placementCells(map, p);
        if (!cells.every(([cx, cy]) => inBounds(map, cx, cy))) { toast('유닛이 맵 밖으로 나갑니다.', true); break; }
        if (cells.some(([cx, cy]) => placementAt(map, cx, cy) >= 0)) { toast('다른 유닛과 겹칩니다.', true); break; }
        map.placements.push(p);
        if (!map.templates.some((tt) => tt.id === t.id)) map.templates.push(normalizeUnit(clone(t)));
        dirty(); break;
      }
      case 'point': {
        const k = map.interactionPoints.findIndex((p) => p.x === x && p.y === y);
        if (k >= 0) map.interactionPoints.splice(k, 1);
        else {
          const id = uniqueId('point_1', map.interactionPoints.map((p) => p.id)).replace(/^point_1_(\d+)$/, 'point_$1');
          map.interactionPoints.push({ id, displayName: mapUi.pointObjective ? '승리 목표' : '상호작용 지점', x, y, owner: -1,
            requiredOwner: mapUi.pointOwner, singleUse: true, activated: false, effect: mapUi.pointObjective ? 1 : 0 });
        }
        dirty(); break;
      }
      case 'erase': {
        const before = map.placements.length + map.coverObjects.length + map.coverSegments.length + map.interactionPoints.length;
        map.placements = map.placements.filter((p) => !placementCells(map, p).some(([cx, cy]) => cx === x && cy === y));
        map.coverObjects = map.coverObjects.filter((o) => !(o.x === x && o.y === y));
        map.coverSegments = map.coverSegments.filter((s) => !(s.x === x && s.y === y));
        map.interactionPoints = map.interactionPoints.filter((p) => !(p.x === x && p.y === y));
        if (before !== map.placements.length + map.coverObjects.length + map.coverSegments.length + map.interactionPoints.length) dirty();
        break;
      }
      default: break;
    }
    mapUi.dragging = mapUi.tool === 'terrain';
    drawMap();
    renderMapSide();
  }

  function drawMap() {
    if (!mapCtx) return;
    const { map, canvas } = mapCtx;
    const g = canvas.getContext('2d');
    const cs = mapUi.cellSize;
    const W = PAD + map.width * cs + 4, H = PAD + map.height * cs + 4;
    g.clearRect(0, 0, W, H);
    const sx = (x) => PAD + x * cs;
    const sy = (y) => (map.height - 1 - y) * cs;

    g.font = '11px sans-serif'; g.fillStyle = '#667085'; g.textAlign = 'center'; g.textBaseline = 'middle';
    for (let x = 0; x < map.width; x++) g.fillText(String(x), sx(x) + cs / 2, map.height * cs + 11);
    g.textAlign = 'right';
    for (let y = 0; y < map.height; y++) g.fillText(String(y), PAD - 5, sy(y) + cs / 2);

    for (let y = 0; y < map.height; y++) for (let x = 0; x < map.width; x++) {
      g.fillStyle = map.walkable[idx(map, x, y)] ? ((x + y) % 2 ? '#f7f3e8' : '#f1ecdf') : '#4a4f5a';
      g.fillRect(sx(x), sy(y), cs, cs);
    }
    g.strokeStyle = 'rgba(0,0,0,.12)'; g.lineWidth = 1;
    for (let x = 0; x <= map.width; x++) { g.beginPath(); g.moveTo(sx(x) + .5, 0); g.lineTo(sx(x) + .5, map.height * cs); g.stroke(); }
    for (let y = 0; y <= map.height; y++) { g.beginPath(); g.moveTo(PAD, y * cs + .5); g.lineTo(PAD + map.width * cs, y * cs + .5); g.stroke(); }

    // 조건 칸·거점
    const conds = [...map.victory.conditions.map((c) => [c, '#1a7f37']), ...map.victory.defeatConditions.map((c) => [c, '#c0262d'])];
    g.setLineDash([4, 3]); g.lineWidth = 2;
    for (const [c, color] of conds) {
      if (c.type !== 'reach_tile' && c.type !== 'hold_point') continue;
      const r = c.type === 'hold_point' ? Math.max(0, c.radius | 0) : 0;
      g.strokeStyle = color;
      g.strokeRect(sx(c.x - r) + 2, sy(c.y + r) + 2, (2 * r + 1) * cs - 4, (2 * r + 1) * cs - 4);
    }
    g.setLineDash([]);

    for (const o of map.coverObjects) {
      g.fillStyle = o.blocksLineOfSight ? '#8a6a43' : '#b89a72';
      const m = cs * 0.18;
      g.fillRect(sx(o.x) + m, sy(o.y) + m, cs - 2 * m, cs - 2 * m);
      g.fillStyle = '#fff'; g.font = `${Math.max(9, cs * 0.24)}px sans-serif`; g.textAlign = 'center';
      g.fillText(`${o.coverDef}/${o.coverGrd}`, sx(o.x) + cs / 2, sy(o.y) + cs / 2);
    }
    for (const s of map.coverSegments) {
      g.strokeStyle = s.blocksLineOfSight ? '#b34700' : '#e07b00';
      g.lineWidth = Math.max(3, cs * 0.12);
      const x0 = sx(s.x), y0 = sy(s.y), x1 = x0 + cs, y1 = y0 + cs, ins = g.lineWidth / 2;
      g.beginPath();
      if (s.edge === 0) { g.moveTo(x0, y0 + ins); g.lineTo(x1, y0 + ins); }
      else if (s.edge === 1) { g.moveTo(x1 - ins, y0); g.lineTo(x1 - ins, y1); }
      else if (s.edge === 2) { g.moveTo(x0, y1 - ins); g.lineTo(x1, y1 - ins); }
      else { g.moveTo(x0 + ins, y0); g.lineTo(x0 + ins, y1); }
      g.stroke();
    }
    for (const p of map.interactionPoints) {
      const cx = sx(p.x) + cs / 2, cy = sy(p.y) + cs / 2, r = cs * 0.3;
      g.fillStyle = p.effect === 1 ? '#f2c94c' : '#f7e3a1';
      g.strokeStyle = '#9a7400'; g.lineWidth = 1.5;
      g.beginPath(); g.moveTo(cx, cy - r); g.lineTo(cx + r, cy); g.lineTo(cx, cy + r); g.lineTo(cx - r, cy); g.closePath(); g.fill(); g.stroke();
      if (p.effect === 1) { g.fillStyle = '#7a4d00'; g.font = `${Math.max(9, cs * 0.3)}px sans-serif`; g.textAlign = 'center'; g.fillText('★', cx, cy + 1); }
    }
    for (const p of map.placements) {
      const cells = placementCells(map, p);
      const xs = cells.map((c) => c[0]), ys = cells.map((c) => c[1]);
      const minX = Math.min(...xs), maxX = Math.max(...xs), minY = Math.min(...ys), maxY = Math.max(...ys);
      const left = sx(minX), top = sy(maxY), w = (maxX - minX + 1) * cs, hh = (maxY - minY + 1) * cs;
      const color = OWNER_COLORS[p.owner] || '#666';
      g.fillStyle = color;
      g.beginPath();
      if (cells.length > 1) g.roundRect ? g.roundRect(left + 4, top + 4, w - 8, hh - 8, 8) : g.rect(left + 4, top + 4, w - 8, hh - 8);
      else g.arc(left + cs / 2, top + cs / 2, cs * 0.36, 0, Math.PI * 2);
      g.fill();
      if (p.isCommander) { g.strokeStyle = '#111'; g.lineWidth = 3; g.stroke(); }
      const t = templateFor(map, p.templateId);
      const label = (t?.displayName || p.templateId || '?').slice(0, cells.length > 1 ? 4 : 2);
      g.fillStyle = '#fff'; g.font = `bold ${Math.max(9, cs * 0.26)}px sans-serif`; g.textAlign = 'center';
      g.fillText(label, left + w / 2, top + hh / 2 + 1);
      if (!map.templates.some((tt) => tt.id === p.templateId)) { g.fillStyle = '#c0262d'; g.fillText('!', left + w - 7, top + 9); }
    }
    if (mapUi.cell && inBounds(map, mapUi.cell.x, mapUi.cell.y)) {
      g.strokeStyle = '#2f6fde'; g.lineWidth = 2.5;
      g.strokeRect(sx(mapUi.cell.x) + 1.5, sy(mapUi.cell.y) + 1.5, cs - 3, cs - 3);
    }
    canvas.classList.toggle('picking', !!mapUi.pick);
  }

  // ── 맵 오른쪽 패널 ──
  function renderMapSide() {
    if (!mapCtx) return;
    const { map, side, dirty } = mapCtx;
    const redraw = () => { dirty(); drawMap(); };
    const els = [];

    // 선택한 칸
    els.push(h('h3', null, '선택한 칸'));
    if (mapUi.pick) els.push(h('div', { class: 'notice info' }, `${mapUi.pick.label}: 맵에서 칸을 누르세요. `, h('button', { class: 'small', onclick: () => { mapUi.pick = null; drawMap(); renderMapSide(); } }, '취소')));
    const c = mapUi.cell;
    if (!c || !inBounds(map, c.x, c.y)) {
      els.push(h('p', { class: 'desc' }, '"선택·정보" 도구로 칸을 누르세요.'));
    } else {
      const i = idx(map, c.x, c.y);
      els.push(h('div', { class: 'row', style: 'margin-bottom:8px' }, h('b', null, `(${c.x}, ${c.y})`),
        checkInput(map.walkable, i, '이동 가능', () => { redraw(); })));
      const pi = placementAt(map, c.x, c.y);
      if (pi >= 0) els.push(placementEditor(map, map.placements[pi], pi, redraw));
      map.coverObjects.forEach((o, k) => {
        if (o.x !== c.x || o.y !== c.y) return;
        els.push(h('div', { class: 'cell-item' },
          h('div', { class: 'head' }, '엄폐물', h('button', { class: 'small danger', onclick: () => { map.coverObjects.splice(k, 1); redraw(); renderMapSide(); } }, '삭제')),
          h('div', { class: 'row' }, '방어', numInput(o, 'coverDef', { min: 0 }, redraw), '자세 방어', numInput(o, 'coverGrd', { min: 0 }, redraw)),
          h('div', { class: 'row', style: 'margin-top:4px' }, checkInput(o, 'blocksLineOfSight', '시야 차단', redraw), '모양 키', textInput(o, 'visualKey', redraw))));
      });
      map.coverSegments.forEach((s, k) => {
        if (s.x !== c.x || s.y !== c.y) return;
        els.push(h('div', { class: 'cell-item' },
          h('div', { class: 'head' }, `엄폐 벽 (${ENUM.coverEdge[s.edge]}쪽)`, h('button', { class: 'small danger', onclick: () => { map.coverSegments.splice(k, 1); redraw(); renderMapSide(); } }, '삭제')),
          h('div', { class: 'row' }, '변', selectInput(s, 'edge', ENUM.coverEdge, redraw), '모양', selectInput(s, 'shape', ENUM.coverShape, redraw)),
          h('div', { class: 'row', style: 'margin-top:4px' }, '방어', numInput(s, 'coverDef', { min: 0 }, redraw), '자세 방어', numInput(s, 'coverGrd', { min: 0 }, redraw)),
          h('div', { class: 'help' }, '0/0이면 전투 규칙의 기본 감쇠(2/1)를 씁니다.'),
          checkInput(s, 'blocksLineOfSight', '시야 차단', redraw)));
      });
      map.interactionPoints.forEach((p, k) => {
        if (p.x !== c.x || p.y !== c.y) return;
        els.push(h('div', { class: 'cell-item' },
          h('div', { class: 'head' }, '상호작용 지점', h('button', { class: 'small danger', onclick: () => { map.interactionPoints.splice(k, 1); redraw(); renderMapSide(); } }, '삭제')),
          h('div', { class: 'grid-form', style: 'grid-template-columns:1fr 1fr' },
            field('id', textInput(p, 'id', redraw)),
            field('이름', textInput(p, 'displayName', redraw)),
            field('효과', selectInput(p, 'effect', ENUM.interactionEffect, redraw)),
            field('쓸 수 있는 진영(-1 누구나)', numInput(p, 'requiredOwner', { min: -1 }, redraw))),
          h('div', { class: 'row', style: 'margin-top:4px' }, checkInput(p, 'singleUse', '한 번만 사용', redraw), checkInput(p, 'activated', '처음부터 활성화', redraw))));
      });
    }

    // 승리·패배 조건
    const v = map.victory;
    els.push(h('h3', null, '승리·패배 조건'));
    els.push(h('p', { class: 'desc' }, '적 전멸은 항상 적용됩니다. 판정 순서: 전멸 > 지휘관 처치 > 패배 조건 > 목표 확보 > 승리 조건.'));
    els.push(h('div', { class: 'row' }, checkInput(v, 'commanderKill', '지휘관 처치 시 패배', () => { redraw(); renderMapSide(); }),
      checkInput(v, 'interactionObjective', '승리 목표 지점 모두 확보 시 승리', () => { redraw(); renderMapSide(); })));
    const condList = (list, asDefeat) => {
      const box = h('div', { style: 'margin-top:8px' }, h('b', null, asDefeat ? '패배 조건' : '승리 조건'));
      list.forEach((cd, i) => box.append(conditionEditor(map, list, cd, i, asDefeat, redraw)));
      const typeSel = h('select', null, D.victoryConditionTypes.map((t) => h('option', { value: t }, CONDITION_LABELS[t] || t)));
      box.append(h('div', { class: 'row' }, typeSel, h('button', { class: 'small', onclick: () => {
        const t = typeSel.value;
        list.push({ type: t, owner: asDefeat ? 0 : 0, value: t === 'survive_rounds' || t === 'hold_point' ? 3 : 0,
          targetId: t === 'unit_lost' ? 'commander' : '', x: c ? c.x : 0, y: c ? c.y : 0, radius: t === 'hold_point' ? 1 : 0 });
        redraw(); renderMapSide();
      } }, '+ 추가')));
      return box;
    };
    els.push(condList(v.conditions, false), condList(v.defeatConditions, true));

    // 검사
    const issues = mapIssues(map);
    els.push(h('h3', null, '맵 검사'));
    els.push(h('ul', { class: 'issues' }, issues.length ? issues.map(([k, t]) => h('li', { class: k }, t)) : h('li', { class: 'ok' }, '✓ 문제를 찾지 못했습니다.')));

    // 유닛 템플릿
    const db = Object.fromEntries(docs.units.data.units.map((u) => [u.id, u]));
    const usedIds = new Set(map.placements.map((p) => p.templateId));
    els.push(h('h3', null, '맵 안의 유닛 값'));
    els.push(h('p', { class: 'desc' }, '전투는 캐릭터 DB가 아니라 맵 안에 복사된 값을 씁니다. 캐릭터를 고쳤다면 맞추기를 누르세요.'));
    els.push(h('table', { class: 'mini' }, h('tbody', null, map.templates.map((t) => {
      const inDb = db[t.id];
      const same = inDb && JSON.stringify(normalizeUnit(inDb)) === JSON.stringify(normalizeUnit(t));
      return h('tr', null, h('td', null, t.displayName || t.id), h('td', { class: 'help' }, t.id),
        h('td', { style: `color:${!inDb ? '#667085' : same ? '#1a7f37' : '#b54708'}` }, !inDb ? '맵 전용' : same ? 'DB와 같음' : 'DB와 다름'),
        h('td', { class: 'help' }, usedIds.has(t.id) ? '' : '배치 없음'));
    }))));
    els.push(h('div', { class: 'row', style: 'margin-top:6px' },
      h('button', { class: 'small', onclick: () => {
        const diff = map.templates.filter((t) => db[t.id] && JSON.stringify(normalizeUnit(db[t.id])) !== JSON.stringify(normalizeUnit(t)));
        if (diff.length && !confirm(`맵 안의 ${diff.map((t) => t.displayName || t.id).join(', ')} 값을 캐릭터 DB 값으로 바꿀까요?`)) return;
        let n = 0;
        map.templates = map.templates.map((t) => { if (db[t.id] && JSON.stringify(normalizeUnit(db[t.id])) !== JSON.stringify(normalizeUnit(t))) { n++; return normalizeUnit(clone(db[t.id])); } return t; });
        for (const id of usedIds) if (!map.templates.some((t) => t.id === id) && db[id]) { map.templates.push(normalizeUnit(clone(db[id]))); n++; }
        if (n) redraw();
        toast(n ? `유닛 ${n}개를 캐릭터 DB 값으로 맞췄습니다.` : '바꿀 것이 없습니다.');
        renderMapSide();
      } }, '캐릭터 DB 값으로 맞추기'),
      h('button', { class: 'small', onclick: () => {
        const before = map.templates.length;
        map.templates = map.templates.filter((t) => usedIds.has(t.id));
        if (before !== map.templates.length) redraw();
        renderMapSide();
      } }, '배치 없는 값 정리')));

    // 허용 스킬
    els.push(h('h3', null, '이 맵에서 쓸 수 있는 스킬'));
    const allowAll = map.allowedSkillIds.length === 0;
    els.push(h('label', { class: 'check' }, h('input', { type: 'checkbox', checked: allowAll, onchange: (e) => {
      map.allowedSkillIds = e.target.checked ? [] : docs.skills.data.skills.map((s) => s.id);
      redraw(); renderMapSide();
    } }), '모든 스킬 허용(목록 비움)'));
    if (!allowAll) {
      els.push(h('div', { class: 'skill-picks', style: 'margin-top:6px' }, docs.skills.data.skills.map((s) => {
        const on = map.allowedSkillIds.includes(s.id);
        return h('label', { class: 'chip' + (on ? ' on' : '') }, h('input', { type: 'checkbox', checked: on, onchange: (e) => {
          map.allowedSkillIds = e.target.checked ? [...map.allowedSkillIds, s.id] : map.allowedSkillIds.filter((x) => x !== s.id);
          redraw(); e.target.parentElement.classList.toggle('on', e.target.checked);
        } }), s.displayName);
      })));
    }
    side.replaceChildren(...els);
  }

  function placementEditor(map, p, pi, redraw) {
    const t = templateFor(map, p.templateId);
    const skills = Object.fromEntries(docs.skills.data.skills.map((s) => [s.id, s]));
    const ownerSel = h('select', { onchange: () => { p.owner = parseInt(ownerSel.value, 10); redraw(); } },
      [0, 1, 2, 3].map((o) => h('option', { value: String(o), selected: o === p.owner }, ownerLabel(o))));
    return h('div', { class: 'cell-item' },
      h('div', { class: 'head' }, `유닛: ${t?.displayName || p.templateId}`, h('button', { class: 'small danger', onclick: () => { map.placements.splice(pi, 1); redraw(); renderMapSide(); } }, '삭제')),
      h('div', { class: 'row' }, '진영', ownerSel, checkInput(p, 'isCommander', '지휘관', redraw)),
      h('div', { class: 'help', style: 'margin-top:4px' }, `템플릿 id: ${p.templateId}${p.footprint.length ? ` · ${p.footprint.length}칸 차지` : ''}`),
      t && t.skillIds.length ? h('div', { style: 'margin-top:6px' }, h('div', { class: 'help' }, '이 배치에서 끌 스킬'),
        h('div', { class: 'skill-picks' }, t.skillIds.map((id) => {
          const off = p.disabledSkillIds.includes(id);
          return h('label', { class: 'chip' + (off ? '' : ' on') }, h('input', { type: 'checkbox', checked: off, onchange: (e) => {
            p.disabledSkillIds = e.target.checked ? [...p.disabledSkillIds, id] : p.disabledSkillIds.filter((x) => x !== id);
            e.target.parentElement.classList.toggle('on', !e.target.checked); redraw();
          } }), skills[id]?.displayName || id);
        }))) : null);
  }

  function conditionEditor(map, list, cd, i, asDefeat, redraw) {
    const usesValue = cd.type === 'survive_rounds' || cd.type === 'hold_point';
    const usesTile = cd.type === 'reach_tile' || cd.type === 'hold_point';
    const usesTarget = cd.type === 'reach_tile' || cd.type === 'unit_lost';
    const ownerSel = h('select', { onchange: () => { cd.owner = parseInt(ownerSel.value, 10); redraw(); } },
      [-1, 0, 1, 2, 3].map((o) => h('option', { value: String(o), selected: o === cd.owner }, ownerLabel(o))));
    const placedIds = [...new Set(map.placements.map((p) => p.templateId))];
    const targetSel = h('select', { onchange: () => { cd.targetId = targetSel.value; redraw(); renderMapSide(); } },
      cd.type !== 'unit_lost' ? h('option', { value: '', selected: !cd.targetId }, '모든 유닛') : null,
      h('option', { value: 'commander', selected: cd.targetId === 'commander' }, '지휘관'),
      placedIds.map((id) => h('option', { value: id, selected: cd.targetId === id }, templateFor(map, id)?.displayName || id)),
      cd.targetId && cd.targetId !== 'commander' && !placedIds.includes(cd.targetId) ? h('option', { value: cd.targetId, selected: true }, `${cd.targetId}(배치 없음)`) : null);
    return h('div', { class: 'cond' },
      h('div', { class: 'row' },
        h('b', null, `${i + 1}. ${CONDITION_LABELS[cd.type] || cd.type}`),
        h('span', { style: 'flex:1' }),
        h('button', { class: 'small', disabled: i === 0, onclick: () => { moveItem(list, i, -1); redraw(); renderMapSide(); } }, '↑'),
        h('button', { class: 'small danger', onclick: () => { list.splice(i, 1); redraw(); renderMapSide(); } }, '삭제')),
      h('div', { class: 'row' }, asDefeat ? '패배하는 진영' : '승리하는 진영', ownerSel),
      usesValue ? h('div', { class: 'row' }, cd.type === 'hold_point' ? '연속 점유 라운드' : '버틸 라운드', numInput(cd, 'value', { min: 1 }, redraw)) : null,
      usesTarget ? h('div', { class: 'row' }, '대상 유닛', targetSel) : null,
      usesTile ? h('div', { class: 'row' }, '칸 x', numInput(cd, 'x', { min: 0, max: map.width - 1 }, redraw), 'y', numInput(cd, 'y', { min: 0, max: map.height - 1 }, redraw),
        h('button', { class: 'small', onclick: () => { mapUi.pick = { doc: docs.maps[currentMap], target: cd, label: `${CONDITION_LABELS[cd.type]} 칸 고르기` }; drawMap(); renderMapSide(); } }, '맵에서 고르기')) : null,
      cd.type === 'hold_point' ? h('div', { class: 'row' }, '반경(0이면 한 칸, 1이면 3×3)', numInput(cd, 'radius', { min: 0, max: 5 }, redraw)) : null);
  }

  // ─── 폴더 열기 ─────────────────────────────────────────────────────────────
  async function openFolder() {
    if (!hasDirApi) {
      toast('이 브라우저는 폴더 열기를 지원하지 않습니다. Chrome이나 Edge를 쓰거나, 각 탭의 "파일 열기"로 파일을 하나씩 여세요.', true);
      return;
    }
    let dir;
    try {
      dir = await window.showDirectoryPicker({ mode: 'readwrite', id: 'srpg-data' });
    } catch (e) {
      if (e.name !== 'AbortError') toast(e.message, true);
      return;
    }
    const found = [];
    const errors = [];
    const load = async (kind, handle, sourceLabel) => {
      try {
        const file = await handle.getFile();
        loadDocText(kind, await file.text(), file.name);
        Object.assign(docs[kind], { handle, name: file.name, source: sourceLabel, dirty: false });
        found.push(file.name);
      } catch (e) { errors.push(e.message); }
    };
    // 실험 설정: 고른 폴더 바로 아래
    const settingsFile = await tryFile(dir, 'srpg-settings.json');
    if (settingsFile) { folders.settingsDir = dir; await load('settings', settingsFile, `폴더 ${dir.name}`); }
    else if (await tryDir(dir, 'Assets') || (await listJson(dir)).some((n) => /\.exe$/i.test(n))) folders.settingsDir = dir;
    // 캐릭터·스킬: SrpData 폴더(고른 폴더가 SrpData 자체여도 됨)
    let dataDir = await tryDir(dir, 'SrpData');
    if (!dataDir && (await tryFile(dir, 'units.json') || await tryFile(dir, 'skills.json'))) dataDir = dir;
    if (dataDir) {
      folders.dataDir = dataDir;
      const u = await tryFile(dataDir, 'units.json');
      if (u) await load('units', u, `폴더 ${dataDir.name}`);
      const s = await tryFile(dataDir, 'skills.json');
      if (s) await load('skills', s, `폴더 ${dataDir.name}`);
    }
    // 맵: SrpMaps 폴더(고른 폴더가 SrpMaps 자체여도 됨)
    let mapsDir = await tryDir(dir, 'SrpMaps');
    if (!mapsDir && dir.name === 'SrpMaps') mapsDir = dir;
    if (!mapsDir && dataDir) {
      // persistentDataPath를 골랐는데 아직 맵을 저장한 적이 없으면 SrpMaps를 만들어 둔다.
      try { mapsDir = await dir.getDirectoryHandle('SrpMaps', { create: true }); } catch (e) { /* 무시 */ }
    }
    if (mapsDir) {
      folders.mapsDir = mapsDir;
      for await (const [name, handle] of mapsDir.entries()) {
        if (handle.kind !== 'file' || !/\.json$/i.test(name)) continue;
        try {
          const file = await handle.getFile();
          const obj = parseJson(await file.text(), name);
          if (!Array.isArray(obj.walkable)) continue;
          const existing = docs.maps.findIndex((m) => m.name === name);
          if (existing >= 0) docs.maps.splice(existing, 1);
          addMapDoc(obj, name, handle, `폴더 ${mapsDir.name}`);
          found.push(`SrpMaps/${name}`);
        } catch (e) { errors.push(e.message); }
      }
      if (docs.maps.length) currentMap = 0;
    }
    if (!found.length && !folders.dataDir && !folders.mapsDir && !folders.settingsDir) {
      toast(`'${dir.name}'에서 게임 데이터를 찾지 못했습니다. 도움말 탭의 폴더 위치를 확인하세요.`, true);
    } else {
      toast(`${found.length}개 파일을 읽었습니다.${found.length ? ' ' + found.slice(0, 6).join(', ') + (found.length > 6 ? ' …' : '') : ''}${errors.length ? ` 오류 ${errors.length}건: ${errors[0]}` : ''}`, errors.length > 0);
    }
    renderAll();
  }

  async function listJson(dir) {
    const names = [];
    try { for await (const [name] of dir.entries()) names.push(name); } catch (e) { /* 무시 */ }
    return names;
  }

  async function saveAll() {
    const tasks = [];
    for (const kind of ['settings', 'units', 'skills']) if (docs[kind].dirty) tasks.push(() => saveDoc(kind));
    docs.maps.forEach((m, i) => { if (m.dirty) tasks.push(() => saveMap(i)); });
    if (!tasks.length) return toast('바뀐 파일이 없습니다.');
    for (const t of tasks) await t();
  }

  // ─── 도움말 ────────────────────────────────────────────────────────────────
  function renderHelp() {
    return h('div', { class: 'panel help-doc' },
      h('h2', null, '사용법'),
      h('ol', null,
        h('li', null, '게임을 한 번 실행해 로비와 전투(또는 메이커)를 열면 데이터 파일이 생깁니다.'),
        h('li', null, '"폴더 열기"로 아래 폴더를 고르면 파일을 한 번에 읽고, 저장할 때 원래 파일에 바로 씁니다(Chrome·Edge).'),
        h('li', null, '다른 브라우저는 각 탭의 "파일 열기"로 열고, "저장"을 누르면 내려받습니다. 내려받은 파일을 같은 이름으로 게임 폴더에 넣으세요.'),
        h('li', null, '저장한 뒤 게임에서: 설정은 로비의 "설정 다시 읽기", 캐릭터·스킬·맵은 전투를 새로 시작하면 반영됩니다.')),
      h('h3', null, '파일 위치 (Windows 빌드)'),
      h('table', { class: 'mini' }, h('tbody', null,
        h('tr', null, h('td', null, '실험 설정'), h('td', null, h('code', null, 'srpg-settings.json')), h('td', null, '게임 실행 파일(.exe) 옆. Unity 에디터에서는 프로젝트 루트.')),
        h('tr', null, h('td', null, '캐릭터·스킬'), h('td', null, h('code', null, 'SrpData\\units.json'), ', ', h('code', null, 'SrpData\\skills.json')), h('td', null, h('code', null, '%USERPROFILE%\\AppData\\LocalLow\\DefaultCompany\\My project\\'))),
        h('tr', null, h('td', null, '맵'), h('td', null, h('code', null, 'SrpMaps\\*.json')), h('td', null, '위와 같은 폴더')))),
      h('p', { class: 'desc' }, '탐색기 주소창에 %USERPROFILE%\\AppData\\LocalLow 를 붙여 넣으면 바로 갑니다. 폴더 열기에서는 "My project" 폴더를 고르면 SrpData와 SrpMaps를 함께 읽습니다. macOS는 ~/Library/Application Support/DefaultCompany/My project/ 입니다.'),
      h('h3', null, '알아 둘 점'),
      h('ul', null,
        h('li', null, '전투는 캐릭터 값을 맵 파일 안에 복사된 값으로 씁니다. 캐릭터를 고치면 맵 탭의 "캐릭터 DB 값으로 맞추기"를 눌러 맵에도 반영하세요. 스킬은 skills.json을 바로 씁니다.'),
        h('li', null, '내장 기본 캐릭터·스킬(id가 기본값과 같은 것)을 고친 값은 개발자가 기본 데이터 버전을 올리면 기본값으로 돌아갑니다(이전 파일은 백업). 오래 쓸 데이터는 복제해서 새 id로 만드세요.'),
        h('li', null, '내장 맵 프리셋은 게임 코드 안에 있습니다. "프리셋 복사해서 새 맵"으로 복사해 저장하면 로비의 맵 목록에서 고를 수 있습니다.'),
        h('li', null, '설정 파일의 "_"로 시작하는 키는 설명입니다. 에디터가 저장할 때 게임과 같은 설명을 다시 넣습니다.'),
        h('li', null, '저장하지 않고 창을 닫으면 브라우저가 한 번 묻습니다. 저장은 각 탭의 "저장" 또는 위의 "바뀐 파일 모두 저장".')),
      h('h3', null, '지원 범위'),
      h('p', { class: 'desc' }, `이 에디터는 게임 코드의 데이터 형식을 그대로 읽고 씁니다. 기본 데이터: 스킬 ${D.skills.skills.length}개(v${D.skills.defaultsVersion}), 캐릭터 ${D.units.units.length}명(v${D.units.defaultsVersion}), 맵 프리셋 ${D.maps.length}개, 설정 키 ${SETTINGS_FIELDS.length}개.`));
  }

  // ─── 화면 ──────────────────────────────────────────────────────────────────
  const TABS = [
    ['settings', '기능·규칙 설정', () => docs.settings.dirty],
    ['units', '캐릭터', () => docs.units.dirty],
    ['skills', '스킬', () => docs.skills.dirty],
    ['maps', '맵', () => docs.maps.some((m) => m.dirty)],
    ['help', '도움말', () => false],
  ];

  function renderTabs() {
    $('#tabs').replaceChildren(...TABS.map(([id, label, isDirty]) =>
      h('button', { class: currentTab === id ? 'active' : '', onclick: () => { currentTab = id; renderAll(); } }, label, isDirty() ? h('span', { class: 'dot' }, '●') : null)));
  }

  function renderStatus() {
    const s = (doc) => `${doc.name}${doc.dirty ? ' *' : ''} (${doc.source})`;
    $('#status').replaceChildren(
      h('span', null, h('b', null, '설정 '), s(docs.settings)),
      h('span', null, h('b', null, '캐릭터 '), `${docs.units.data.units.length}명 · `, s(docs.units)),
      h('span', null, h('b', null, '스킬 '), `${docs.skills.data.skills.length}개 · `, s(docs.skills)),
      h('span', null, h('b', null, '맵 '), `${docs.maps.length}개 열림${docs.maps.some((m) => m.dirty) ? ' *' : ''}`),
      h('span', null, h('b', null, '연결한 폴더 '), [folders.settingsDir && `설정: ${folders.settingsDir.name}`, folders.dataDir && `데이터: ${folders.dataDir.name}`, folders.mapsDir && `맵: ${folders.mapsDir.name}`].filter(Boolean).join(' · ') || '없음'));
  }

  function renderMain() {
    const main = $('#main');
    const scroll = window.scrollY;
    mapCtx = null;
    let view;
    if (currentTab === 'settings') view = renderSettings();
    else if (currentTab === 'units') view = renderUnits();
    else if (currentTab === 'skills') view = renderSkills();
    else if (currentTab === 'maps') view = renderMapsSafe();
    else view = renderHelp();
    main.replaceChildren(view);
    window.scrollTo(0, scroll);
    if (currentTab === 'maps' && mapCtx) { drawMap(); }
  }

  function renderMapsSafe() {
    // renderMaps는 캔버스를 문서에 붙이기 전에 그리므로, 붙인 뒤 다시 그린다(renderMain).
    return renderMaps();
  }

  function renderAll() {
    renderTabs();
    renderStatus();
    renderMain();
  }

  $('#btn-open-folder').addEventListener('click', openFolder);
  $('#btn-save-all').addEventListener('click', saveAll);
  if (!hasDirApi) $('#btn-open-folder').title = '이 브라우저는 폴더 열기를 지원하지 않습니다(Chrome·Edge에서 사용). 각 탭의 "파일 열기"를 쓰세요.';
  window.addEventListener('beforeunload', (e) => {
    const dirty = docs.settings.dirty || docs.units.dirty || docs.skills.dirty || docs.maps.some((m) => m.dirty);
    if (dirty) { e.preventDefault(); e.returnValue = ''; }
  });

  // 테스트·자동화용: 브라우저 콘솔에서 상태를 볼 수 있게 둔다.
  window.SRPG_EDITOR = { docs, buildText, buildMapText, buildSettingsText, loadDocText, addMapDoc, renderAll, mapIssues, resizeMap, normalizeMap };

  renderAll();
})();
