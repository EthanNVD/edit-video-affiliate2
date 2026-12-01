(() => {
  'use strict';

  const $ = id => document.getElementById(id);
  let token = new URLSearchParams(location.hash.slice(1)).get('token') || '';
  try {
    if (token) sessionStorage.setItem('clonevoice.sessionToken', token);
    else token = sessionStorage.getItem('clonevoice.sessionToken') || '';
  } catch { /* Authentication still works for the current page when storage is unavailable. */ }
  if (location.hash) history.replaceState(null, '', location.pathname + location.search);
  const pageNames = { clone: 'Clone giọng', voices: 'Thư viện giọng', create: 'Tạo nội dung', plan: 'Kế hoạch', setup: 'Thiết lập' };
  const backendNames = { auto: 'Tự động', cpu: 'CPU', cuda: 'NVIDIA · CUDA', vulkan: 'AMD · Vulkan' };
  const backendNotes = {
    auto: 'Ưu tiên GPU tương thích. Dùng CPU khi GPU chưa sẵn sàng.',
    cpu: 'Chạy bằng CPU, không cần card đồ họa. Tốc độ phụ thuộc máy và độ dài văn bản.',
    cuda: 'Dùng GPU NVIDIA có driver tương thích. App chuẩn bị thành phần CUDA còn thiếu.',
    vulkan: 'Dùng GPU AMD qua Vulkan: nhanh hơn CPU hàng chục lần. Nếu engine GPU dừng đột ngột, app tự khởi động lại và tiếp tục đoạn đang dở; chỉ chuyển CPU khi GPU lỗi lặp lại.'
  };
  const activeStates = new Set(['preparing', 'downloading', 'loading', 'generating', 'running', 'starting', 'checking', 'installing', 'cancelling']);
  const audio = $('reference-audio');
  let appState = null;
  let connected = false;
  let selectedVoiceId = '';
  let currentOutputId = '';
  let lastCompletedOutputId = '';
  let selectedBackend = 'auto';
  let actionBusy = '';
  let pendingReference = null;
  let clonedReferenceId = '';
  let clonedVoiceId = '';
  let settingsDirty = false;
  let editingScriptId = '';
  let queueSignature = '';
  let voiceSignature = '';
  let outputSignature = '';
  let referenceAudioId = '';
  let outputAudioId = '';
  let initializedSettings = false;
  let inFlightState = null;
  let pollTimer = null;
  let toastTimer = null;
  let draftLoaded = false;
  let draftUserChanged = false;
  let draftLoadInFlight = null;
  let draftSaveInFlight = false;
  let draftTimer = null;
  let draftVersion = 0;

  const voices = () => Array.isArray(appState?.voices) ? appState.voices : [];
  const outputs = () => Array.isArray(appState?.outputs) ? appState.outputs : [];
  // Windows voices read text directly: nothing is cloned, so they carry no commitment requirement.
  const systemVoices = () => (Array.isArray(appState?.systemVoices) ? appState.systemVoices : []).map(voice => ({ ...voice, system: true, consent: true }));
  const allVoices = () => voices().concat(systemVoices());
  const currentVoice = () => allVoices().find(voice => voice.id === selectedVoiceId);
  // Only cloned voices of real people need the commitment; shipped synthetic presets and Windows voices do not.
  const needsConsent = voice => !!voice && !voice.system && !voice.preset && !voice.consent;
  const languageNames = { 'vi-VN': 'Tiếng Việt', 'en-US': 'Tiếng Anh (Mỹ)', 'en-GB': 'Tiếng Anh (Anh)', 'en-AU': 'Tiếng Anh (Úc)', 'en-IN': 'Tiếng Anh (Ấn Độ)' };
  const languageName = code => languageNames[code] || code;
  const systemVoiceLabel = voice => voice.name.replace(/^Microsoft\s+/, '') + ' · ' + languageName(voice.language) + ' · ' + (voice.gender === 'female' ? 'Nữ' : 'Nam');
  const voiceAudioUrl = voice => mediaUrl((voice.system ? '/api/system-voices/' : '/api/voices/') + encodeURIComponent(voice.id) + '/audio');

  function appendVoiceOptions(select, includeUnsigned = true) {
    const cloned = voices().filter(voice => !voice.preset);
    const presets = voices().filter(voice => voice.preset);
    const system = systemVoices();
    if (cloned.length) {
      const group = document.createElement('optgroup');
      group.label = 'Giọng đã clone';
      cloned.forEach(voice => group.append(new Option(voice.name + (needsConsent(voice) && includeUnsigned ? ' (chưa ký cam kết)' : ''), voice.id)));
      select.append(group);
    }
    if (presets.length) {
      const group = document.createElement('optgroup');
      group.label = 'Giọng có sẵn (tiếng Việt)';
      presets.forEach(voice => group.append(new Option(voice.name + (voice.description ? ' · ' + voice.description : ''), voice.id)));
      select.append(group);
    }
    if (system.length) {
      const group = document.createElement('optgroup');
      group.label = 'Giọng Microsoft (Windows)';
      system.forEach(voice => group.append(new Option(systemVoiceLabel(voice), voice.id)));
      select.append(group);
    }
  }
  const currentOutput = () => outputs().find(output => output.id === currentOutputId);
  const isActive = item => !!item && activeStates.has(item.state);
  const isOperating = () => !!appState?.busy || isActive(appState?.job) || isActive(appState?.setup);

  function getSaved(key, fallback = '') {
    try { return localStorage.getItem('clonevoice.' + key) ?? fallback; }
    catch { return fallback; }
  }

  function saveLocal(key, value) {
    try { localStorage.setItem('clonevoice.' + key, String(value)); }
    catch { /* The current draft remains available even when profile storage is full. */ }
  }

  function draftSnapshot() {
    return { text: $('speech-text').value, voiceId: selectedVoiceId, speed: Number($('speed').value) };
  }

  function queueDraftSave() {
    draftUserChanged = true;
    draftVersion++;
    saveLocal('draftPending', '1');
    clearTimeout(draftTimer);
    draftTimer = setTimeout(flushDraft, 700);
  }

  async function flushDraft() {
    if (!draftLoaded || !connected || !draftUserChanged || draftSaveInFlight) return;
    draftSaveInFlight = true;
    const version = draftVersion;
    try {
      await api('/api/draft', { method: 'PUT', body: draftSnapshot() });
      if (version === draftVersion) {
        draftUserChanged = false;
        saveLocal('draftPending', '0');
        $('draft-status').textContent = 'Không giới hạn ký tự · Tự chia đoạn · Chạy đến khi hoàn tất.';
      } else {
        clearTimeout(draftTimer);
        draftTimer = setTimeout(flushDraft, 700);
      }
    } catch {
      $('draft-status').textContent = 'Văn bản đang giữ tạm trên máy này.';
    } finally { draftSaveInFlight = false; }
  }

  async function loadDraft() {
    if (draftLoadInFlight) return draftLoadInFlight;
    draftLoadInFlight = (async () => {
      try {
        const draft = await api('/api/draft');
        draftLoaded = true;
        if (!draftUserChanged && getSaved('draftPending') !== '1' && draft) {
          $('speech-text').value = typeof draft.text === 'string' ? draft.text : '';
          const speed = Number(draft.speed);
          $('speed').value = Number.isFinite(speed) && speed >= 0.8 && speed <= 1.2 ? speed : 1;
          $('speed-value').value = Number($('speed').value).toFixed(2) + '×';
          saveLocal('speed', $('speed').value);
          selectVoice(draft.voiceId || '', false, false);
          updateCounter();
        } else if (draftUserChanged || getSaved('draftPending') === '1') {
          draftUserChanged = true;
          await flushDraft();
        }
      } catch {
        $('draft-status').textContent = 'Văn bản đang giữ tạm trên máy này.';
      }
    })();
    try { await draftLoadInFlight; }
    finally { draftLoadInFlight = null; }
  }

  function notify(message) {
    $('toast').textContent = message;
    $('toast').classList.add('visible');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => $('toast').classList.remove('visible'), 5500);
  }

  function showPage(name, focus = false) {
    if (!Object.hasOwn(pageNames, name)) return;
    document.querySelectorAll('.page').forEach(page => page.classList.toggle('active', page.id === 'page-' + name));
    document.querySelectorAll('.nav [data-page]').forEach(button => {
      const active = button.dataset.page === name;
      button.classList.toggle('active', active);
      if (active) button.setAttribute('aria-current', 'page');
      else button.removeAttribute('aria-current');
    });
    $('breadcrumb').textContent = pageNames[name];
    window.scrollTo({ top: 0, behavior: 'auto' });
    if (focus) {
      const heading = $(name + '-title');
      heading.setAttribute('tabindex', '-1');
      heading.focus({ preventScroll: true });
    }
  }

  function readableError(error) {
    if (error.name === 'AbortError') return 'Ứng dụng phản hồi chậm. Hãy chờ một chút rồi thử lại.';
    if (error instanceof TypeError) return 'Chưa kết nối được ứng dụng. Hãy giữ cửa sổ CloneVoice đang mở.';
    return String(error.message || 'Chưa thực hiện được thao tác này. Hãy thử lại.').slice(0, 500);
  }

  async function api(path, options = {}) {
    const headers = { 'X-CloneVoice-Token': token, ...options.headers };
    if (options.body !== undefined) headers['Content-Type'] = 'application/json';
    const response = await fetch(path, {
      ...options,
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      cache: 'no-store',
      credentials: 'same-origin'
    });
    let result = null;
    if (response.status !== 204) {
      const contentType = response.headers.get('Content-Type') || '';
      if (contentType.includes('json')) result = await response.json();
      else if (!response.ok) result = { error: 'Ứng dụng chưa sẵn sàng cho thao tác này.' };
    }
    if (!response.ok) {
      if (response.status === 401 || response.status === 403) {
        throw new Error('Phiên làm việc đã hết hiệu lực. Hãy đóng và mở lại CloneVoice.');
      }
      throw new Error(typeof result?.error === 'string' ? result.error : 'Chưa thực hiện được thao tác này. Hãy thử lại.');
    }
    return result;
  }

  function mediaUrl(path) {
    return path + '?token=' + encodeURIComponent(token);
  }

  function duration(seconds) {
    if (!Number.isFinite(Number(seconds)) || Number(seconds) <= 0) return '—';
    const rounded = Math.round(Number(seconds));
    return Math.floor(rounded / 60) + ':' + String(rounded % 60).padStart(2, '0');
  }

  function fileSize(bytes) {
    const count = Number(bytes);
    if (!Number.isFinite(count) || count < 0) return '—';
    if (count < 1024 * 1024) return (count / 1024).toLocaleString('vi-VN', { maximumFractionDigits: 0 }) + ' KB';
    if (count < 1024 * 1024 * 1024) return (count / 1024 / 1024).toLocaleString('vi-VN', { maximumFractionDigits: 1 }) + ' MB';
    return (count / 1024 / 1024 / 1024).toLocaleString('vi-VN', { maximumFractionDigits: 2 }) + ' GB';
  }

  function dateLabel(value) {
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return '';
    return date.toLocaleString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
  }

  function icon(name) {
    const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    svg.classList.add('icon-small');
    svg.setAttribute('aria-hidden', 'true');
    const use = document.createElementNS('http://www.w3.org/2000/svg', 'use');
    use.setAttribute('href', '#i-' + name);
    svg.append(use);
    return svg;
  }

  function makeButton(label, onClick, className = 'button', iconName = '') {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = className;
    if (iconName) button.append(icon(iconName));
    button.append(document.createTextNode(label));
    button.addEventListener('click', onClick);
    return button;
  }

  function updateCounter() {
    const text = $('speech-text').value;
    $('character-count').textContent = text.length.toLocaleString('vi-VN');
    saveLocal('draft', text);
    $('generation-notice').hidden = true;
    renderControls();
  }

  function renderBackend() {
    document.querySelectorAll('[data-backend]').forEach(button => button.setAttribute('aria-pressed', String(button.dataset.backend === selectedBackend)));
    $('backend-note').textContent = backendNotes[selectedBackend] || backendNotes.auto;
    const effective = (isActive(appState?.job) ? appState.job.effectiveBackend : '') || appState?.engine?.backend;
    $('effective-backend').textContent = backendNames[effective] || 'Chưa khởi chạy';
    const fallback = effective === 'cpu' && (selectedBackend === 'cuda' || selectedBackend === 'vulkan')
      && (isActive(appState?.job) || appState?.engine?.requestedBackend === selectedBackend);
    $('fallback-notice').hidden = !fallback;
    if (fallback) $('fallback-notice').textContent = 'GPU chưa sẵn sàng. Bản thu này đang dùng CPU.';
  }

  // ---- Run mode (quality + parallel engines), shared by Create and Plan pages ----
  const qualityPresets = [
    { steps: 8, label: 'Nhanh', note: '8 bước' },
    { steps: 16, label: 'Cân bằng', note: '16 bước' },
    { steps: 32, label: 'Chất lượng cao', note: '32 bước' }
  ];

  function currentParallelism() {
    const value = Number(appState?.settings?.parallelism);
    return Number.isInteger(value) && value >= 1 && value <= 20 ? value : 1;
  }

  function effectiveDevice() {
    const running = appState?.engine?.running ? appState.engine.backend : '';
    if (selectedBackend !== 'auto') return selectedBackend;
    if (running) return running;
    const vendor = appState?.hardware?.gpuVendor;
    return vendor === 'nvidia' ? 'cuda' : vendor === 'amd' || vendor === 'intel' ? 'vulkan' : 'cpu';
  }

  function settingsBody(patch = {}) {
    const settings = appState?.settings || {};
    return {
      backend: selectedBackend,
      parallelism: currentParallelism(),
      threads: settings.threads ?? 0,
      textChunkSize: settings.textChunkSize ?? 250,
      inferenceSteps: settings.inferenceSteps ?? 32,
      ...patch
    };
  }

  async function saveRunMode(patch, message) {
    const result = await runAction('runmode', () => api('/api/settings', { method: 'POST', body: settingsBody(patch) }));
    if (result) { renderState(); if (message) notify(message); }
  }

  function buildRunMode(container) {
    container.replaceChildren();
    const quality = document.createElement('div');
    quality.className = 'runmode-group';
    const qualityLabel = document.createElement('div');
    qualityLabel.className = 'label';
    qualityLabel.textContent = 'Chất lượng / tốc độ';
    const qualityRow = document.createElement('div');
    qualityRow.className = 'segmented';
    qualityRow.setAttribute('role', 'group');
    qualityRow.setAttribute('aria-label', 'Chất lượng / tốc độ');
    qualityPresets.forEach(preset => {
      const button = document.createElement('button');
      button.type = 'button';
      button.dataset.steps = String(preset.steps);
      const strong = document.createElement('strong');
      strong.textContent = preset.label;
      const note = document.createElement('span');
      note.textContent = preset.note;
      button.append(strong, note);
      button.addEventListener('click', () => saveRunMode({ inferenceSteps: preset.steps }, 'Đã chọn chất lượng ' + preset.label.toLowerCase() + '.'));
      qualityRow.append(button);
    });
    const qualityNote = document.createElement('p');
    qualityNote.className = 'field-help';
    qualityNote.dataset.role = 'quality-note';
    quality.append(qualityLabel, qualityRow, qualityNote);

    const parallel = document.createElement('div');
    parallel.className = 'runmode-group';
    const parallelLabel = document.createElement('div');
    parallelLabel.className = 'label';
    parallelLabel.textContent = 'Số tiến trình chạy song song';
    const parallelRow = document.createElement('div');
    parallelRow.className = 'segmented compact';
    parallelRow.dataset.role = 'parallel-row';
    parallelRow.setAttribute('role', 'group');
    parallelRow.setAttribute('aria-label', 'Số tiến trình chạy song song');
    const parallelNote = document.createElement('p');
    parallelNote.className = 'field-help';
    parallelNote.dataset.role = 'parallel-note';
    const parallelStatus = document.createElement('p');
    parallelStatus.className = 'parallelism-status';
    parallelStatus.dataset.role = 'parallel-status';
    parallelStatus.setAttribute('role', 'status');
    parallel.append(parallelLabel, parallelRow, parallelNote, parallelStatus);
    container.append(quality, parallel);
    container.dataset.built = '1';
  }

  function renderRunMode() {
    const settings = appState?.settings || {};
    const steps = Number(settings.inferenceSteps) || 32;
    const parallelism = currentParallelism();
    const device = effectiveDevice();
    const logical = Number(appState?.hardware?.logicalProcessors) || 0;
    const threads = Number(settings.threads) || logical;
    const maxParallel = Math.max(1, Number(appState?.hardware?.maxParallel) || 1);
    const shown = Math.min(8, Math.max(4, maxParallel, parallelism));
    const preset = qualityPresets.find(item => item.steps === steps);
    const job = appState?.job;
    const workers = isActive(job) ? Number(job.parallelWorkers) || 0 : appState?.engine?.running ? Number(appState.engine.parallelWorkers) || 0 : 0;
    document.querySelectorAll('[data-runmode]').forEach(container => {
      if (!container.dataset.built) buildRunMode(container);
      container.querySelectorAll('[data-steps]').forEach(button => button.setAttribute('aria-pressed', String(Number(button.dataset.steps) === steps)));
      container.querySelector('[data-role="quality-note"]').textContent = (preset ? '' : 'Đang dùng ' + steps + ' bước (tùy chỉnh trong Thiết lập). ') +
        (device === 'cpu'
          ? 'Trên CPU, thời gian tỉ lệ thuận với số bước: 16 bước nhanh gần gấp đôi 32 bước, giọng vẫn rõ.'
          : 'GPU đủ nhanh để dùng 32 bước; giảm bước khi cần bản nháp nhanh.');
      const row = container.querySelector('[data-role="parallel-row"]');
      if (row.childElementCount !== shown) {
        row.replaceChildren();
        for (let count = 1; count <= shown; count++) {
          const button = document.createElement('button');
          button.type = 'button';
          button.dataset.parallel = String(count);
          const strong = document.createElement('strong');
          strong.textContent = String(count);
          button.append(strong);
          if (count === 1) {
            const tag = document.createElement('span');
            tag.textContent = 'Khuyến nghị';
            button.append(tag);
          }
          button.addEventListener('click', () => saveRunMode({ parallelism: count }, count === 1 ? 'Chạy 1 tiến trình dùng toàn bộ CPU.' : 'Chạy ' + count + ' tiến trình song song.'));
          row.append(button);
        }
      }
      row.querySelectorAll('[data-parallel]').forEach(button => {
        const count = Number(button.dataset.parallel);
        button.setAttribute('aria-pressed', String(count === parallelism));
        button.dataset.unavailable = String(count > maxParallel && count !== parallelism);
        button.title = count > maxParallel ? 'RAM trống hiện chưa đủ cho ' + count + ' tiến trình (mỗi tiến trình khoảng 3 GB).' : '';
      });
      container.querySelector('[data-role="parallel-note"]').textContent = device === 'cpu'
        ? 'Mỗi tiến trình nạp riêng một bản model (~3 GB RAM) và chia nhau ' + (threads || 'các') + ' luồng CPU. Trên CPU, 1 tiến trình dùng hết các luồng gần như nhanh bằng chạy song song nhưng tốn ít RAM hơn nhiều.'
        : 'Mỗi tiến trình nạp thêm một bản model vào bộ nhớ GPU. Chỉ tăng khi card có nhiều VRAM (từ 8 GB) và văn bản dài nhiều đoạn.';
      let status = 'RAM trống hiện đủ cho tối đa ' + maxParallel + ' tiến trình.';
      if (device === 'cpu' && logical) status += ' CPU: ' + threads + '/' + logical + ' luồng' + (parallelism > 1 ? ' (≈' + Math.max(1, Math.floor(threads / parallelism)) + ' luồng mỗi tiến trình)' : '') + '.';
      if (workers > 0) status += ' Đang chạy: ' + workers + ' tiến trình.';
      if (parallelism > maxParallel) status += ' Lượt tới app sẽ tự dùng ' + maxParallel + ' vì thiếu RAM.';
      container.querySelector('[data-role="parallel-status"]').textContent = status;
    });
    const summary = (backendNames[device] || device) + ' · ' + (preset ? preset.label : steps + ' bước') + ' · ' + parallelism + ' tiến trình';
    document.querySelectorAll('[data-runmode-summary]').forEach(tag => { tag.textContent = summary; });
  }

  // ---- Plan table ----
  const stateLabels = { pending: 'Chờ chạy', running: 'Đang tạo', completed: 'Đã xong', error: 'Lỗi' };
  let openEditorId = '';
  const editorDrafts = new Map();

  function elapsedLabel(seconds) {
    if (!Number.isFinite(seconds) || seconds < 0) return '';
    const total = Math.round(seconds);
    const hours = Math.floor(total / 3600);
    const minutes = Math.floor((total % 3600) / 60);
    if (hours) return hours + ' giờ ' + minutes + ' phút';
    if (minutes) return minutes + ' phút ' + (total % 60) + ' giây';
    return (total % 60) + ' giây';
  }

  function renderPlanTextCount() {
    $('plan-text-count').textContent = $('plan-text').value.length.toLocaleString('vi-VN') + ' ký tự';
    renderControls();
  }

  async function addPlanScripts(scripts, errorTarget) {
    const voiceId = $('plan-voice').value;
    const speed = Number($('plan-speed').value);
    if (!voiceId) { notify('Hãy clone và chọn một giọng trước.'); return null; }
    if (!Number.isFinite(speed) || speed < 0.5 || speed > 2) { $('plan-speed').focus(); notify('Tốc độ đọc từ 0,5 đến 2.'); return null; }
    $('queue-notice').hidden = true;
    const run = $('plan-run-now').checked;
    const result = await runAction('plan-add', () => api('/api/queue/bulk', { method: 'POST', body: { voiceId, speed, items: scripts, run } }), errorTarget);
    if (result?.started) { clearTimeout(pollTimer); pollTimer = setTimeout(pollState, 1000); }
    return result;
  }

  function planRunNote(result) {
    if (result?.status === 'started') return '. Đang chạy kế hoạch.';
    if (result?.status === 'running' || appState?.queue?.running) return '. Kế hoạch đang chạy sẽ tự làm tiếp các mục này.';
    if (result?.status === 'waiting') return '. Kế hoạch sẽ tự chạy khi bản đang tạo xong.';
    return '.';
  }

  // Many files at once, from "Chọn file…" or "Chọn thư mục…": .txt is read continuously, .srt is dubbed on its timestamps.
  async function importPlanFiles(fileList) {
    const all = [...fileList];
    const files = all.filter(file => /\.(txt|srt)$/i.test(file.name))
      .sort((a, b) => (a.webkitRelativePath || a.name).localeCompare(b.webkitRelativePath || b.name, 'vi', { numeric: true, sensitivity: 'base' }));
    if (!files.length) { notify(all.length ? 'Không có file .txt hoặc .srt trong lựa chọn này.' : 'Chưa chọn file nào.'); return; }
    const scripts = [];
    const skipped = [];
    for (const file of files) {
      if (file.size > 20 * 1024 * 1024) { skipped.push(file.name); continue; }
      const text = (await file.text()).replace(/^﻿/, '').trim();
      if (!text) { skipped.push(file.name); continue; }
      const kind = /\.srt$/i.test(file.name) ? 'srt' : 'text';
      scripts.push({ name: file.name.replace(/\.(txt|srt)$/i, '').slice(0, 150), text, kind });
    }
    if (!scripts.length) { notify('Các file đã chọn trống hoặc quá lớn.'); return; }
    const result = await addPlanScripts(scripts, $('queue-notice'));
    if (!result) return;
    const subtitles = scripts.filter(item => item.kind === 'srt').length;
    let message = 'Đã thêm ' + result.added + ' kịch bản' + (subtitles ? ' (' + subtitles + ' file SRT)' : '');
    if (skipped.length) message += '; bỏ qua ' + skipped.length + ' file trống/quá 20 MB';
    if (all.length > files.length) message += '; bỏ qua ' + (all.length - files.length) + ' file không phải .txt/.srt';
    notify(message + planRunNote(result));
  }

  function fillVoiceSelect(select, value, missingName = '') {
    const list = allVoices();
    const signature = JSON.stringify(list.map(voice => [voice.id, voice.name, !!voice.consent])) + '|' + value + '|' + missingName;
    if (select.dataset.signature === signature) return;
    select.dataset.signature = signature;
    select.replaceChildren();
    if (value && !list.some(voice => voice.id === value)) {
      const option = new Option((missingName || 'Giọng') + ' (đã xóa)', value);
      option.disabled = true;
      select.append(option);
    }
    if (!list.length) select.append(new Option('Chưa có giọng — hãy clone trước', ''));
    appendVoiceOptions(select);
    select.value = value || list[0]?.id || '';
  }

  async function patchScript(id, body) {
    return runAction('plan-edit', () => api('/api/queue/' + encodeURIComponent(id), { method: 'PATCH', body }), $('queue-notice'));
  }

  async function openEditor(id) {
    if (openEditorId === id) { openEditorId = ''; queueSignature = ''; renderQueue(); return; }
    if (!editorDrafts.has(id)) {
      const item = await runAction('plan-load', () => api('/api/queue/' + encodeURIComponent(id)), $('queue-notice'));
      if (!item?.id) return;
      editorDrafts.set(id, item.text);
    }
    openEditorId = id;
    queueSignature = '';
    renderQueue();
    const editor = document.querySelector('.plan-editor textarea');
    if (editor) editor.focus();
  }

  function playPlanOutput(outputId, button) {
    const player = $('plan-audio');
    if (player.dataset.outputId === outputId && !player.paused) { player.pause(); return; }
    audio.pause();
    $('output-audio').pause();
    player.dataset.outputId = outputId;
    player.src = mediaUrl('/api/outputs/' + encodeURIComponent(outputId) + '/audio');
    player.play().catch(() => notify('Chưa phát được bản thu. Bạn có thể lưu WAV để nghe.'));
    document.querySelectorAll('[data-play-output]').forEach(item => { item.textContent = '▶ Nghe'; });
    button.textContent = '⏸ Dừng';
  }

  function renderPlanProgress(items) {
    const queue = appState?.queue;
    const job = appState?.job;
    const total = items.length;
    const done = items.filter(item => item.state === 'completed').length;
    const errors = items.filter(item => item.state === 'error').length;
    const pending = items.filter(item => item.state === 'pending').length;
    const running = items.find(item => item.state === 'running');
    const remainingChars = items.filter(item => item.state === 'pending' || item.state === 'running')
      .reduce((sum, item) => sum + Number(item.textLength || 0), 0);
    let fraction = done + errors;
    if (running && isActive(job) && Number(job.totalChunks) > 0) fraction += Math.min(1, Number(job.completedChunks || 0) / Number(job.totalChunks));
    $('plan-progress').max = Math.max(1, total);
    $('plan-progress').value = fraction;
    // Estimate from finished scripts of this plan: seconds per character on this machine and mode.
    const timed = items.filter(item => item.state === 'completed' && item.startedAt && item.finishedAt);
    const timedSeconds = timed.reduce((sum, item) => sum + (new Date(item.finishedAt) - new Date(item.startedAt)) / 1000, 0);
    const timedChars = timed.reduce((sum, item) => sum + Number(item.textLength || 0), 0);
    let eta = '';
    if (timedChars > 0 && remainingChars > 0) eta = 'Ước tính còn ~' + elapsedLabel(timedSeconds / timedChars * remainingChars);
    const stats = [
      ['Tổng', total], ['Chờ', pending], ['Đang tạo', running ? 1 : 0], ['Đã xong', done], ['Lỗi', errors],
      ['Ký tự còn lại', remainingChars.toLocaleString('vi-VN')]
    ];
    const box = $('plan-stats');
    box.replaceChildren(...stats.map(([label, value]) => {
      const chip = document.createElement('div');
      chip.className = 'plan-stat' + (label === 'Lỗi' && errors ? ' is-error' : '');
      const strong = document.createElement('strong');
      strong.textContent = String(value);
      const span = document.createElement('span');
      span.textContent = label;
      chip.append(strong, span);
      return chip;
    }));
    const waitingNote = queue?.waiting ? 'Kế hoạch sẽ tự chạy khi bản đang tạo ở trang Tạo nội dung xong. ' : '';
    $('queue-status').textContent = waitingNote + (queue?.message || 'Thêm kịch bản rồi bấm Chạy kế hoạch.') + (eta ? ' · ' + eta : '');
    $('nav-plan-count').hidden = pending + (running ? 1 : 0) === 0;
    $('nav-plan-count').textContent = String(pending + (running ? 1 : 0));
    if (running) {
      const cell = document.querySelector('tr[data-id="' + running.id + '"] .plan-state-detail');
      if (cell) {
        const parts = [];
        if (isActive(job) && Number(job.totalChunks) > 0) parts.push(Number(job.completedChunks || 0) + '/' + job.totalChunks + ' đoạn');
        if (running.startedAt) parts.push(elapsedLabel((Date.now() - new Date(running.startedAt)) / 1000));
        if (isActive(job) && job.state !== 'generating' && job.message) parts.push(job.message);
        cell.textContent = parts.join(' · ');
      }
    }
  }

  function renderQueue() {
    const items = Array.isArray(appState?.queue?.items) ? appState.queue.items : [];
    renderPlanProgress(items);
    const signature = JSON.stringify([items, voices().map(voice => [voice.id, voice.name]), outputs().map(output => output.id), openEditorId]);
    if (signature === queueSignature) return;
    queueSignature = signature;
    const body = $('queue-list');
    body.replaceChildren();
    $('plan-empty').hidden = items.length > 0;
    items.forEach((item, index) => {
      const locked = item.state === 'completed' || item.state === 'running';
      const row = document.createElement('tr');
      row.dataset.id = item.id;
      row.className = 'plan-row is-' + item.state;

      const indexCell = document.createElement('td');
      indexCell.className = 'col-index';
      indexCell.textContent = String(index + 1);

      const scriptCell = document.createElement('td');
      const name = document.createElement('input');
      name.className = 'field plan-name';
      name.value = item.name;
      name.maxLength = 150;
      name.setAttribute('aria-label', 'Tên kịch bản ' + (index + 1));
      name.dataset.locked = String(locked);
      name.addEventListener('change', () => { if (name.value.trim()) patchScript(item.id, { name: name.value.trim() }); else name.value = item.name; });
      const preview = document.createElement('div');
      preview.className = 'plan-preview';
      preview.textContent = (item.preview || '').replace(/\s+/g, ' ');
      const meta = document.createElement('div');
      meta.className = 'plan-meta';
      meta.textContent = item.kind === 'srt'
        ? 'SRT · ' + Number(item.cueCount || 0).toLocaleString('vi-VN') + ' câu · ' + duration(item.mediaSeconds)
        : Number(item.textLength || 0).toLocaleString('vi-VN') + ' ký tự';
      if (item.kind === 'srt') meta.classList.add('is-srt');
      if (!locked) {
        const edit = makeButton(openEditorId === item.id ? 'Đóng nội dung' : 'Sửa nội dung', () => openEditor(item.id), 'text-button');
        meta.append(' · ', edit);
      }
      scriptCell.append(name, preview, meta);

      const voiceCell = document.createElement('td');
      voiceCell.className = 'col-voice';
      const voice = document.createElement('select');
      voice.className = 'field';
      voice.setAttribute('aria-label', 'Giọng cho kịch bản ' + (index + 1));
      fillVoiceSelect(voice, item.voiceId, item.voiceName);
      voice.dataset.locked = String(locked);
      voice.addEventListener('change', () => patchScript(item.id, { voiceId: voice.value }));
      voiceCell.append(voice);

      const speedCell = document.createElement('td');
      speedCell.className = 'col-speed';
      const speed = document.createElement('input');
      speed.className = 'field';
      speed.type = 'number';
      speed.min = '0.8'; speed.max = '1.2'; speed.step = '0.05';
      speed.value = Number(item.speed || 1).toFixed(2);
      speed.setAttribute('aria-label', 'Tốc độ kịch bản ' + (index + 1));
      speed.dataset.locked = String(locked);
      speed.addEventListener('change', () => {
        const value = Number(speed.value);
        if (Number.isFinite(value) && value >= 0.5 && value <= 2) patchScript(item.id, { speed: value });
        else speed.value = Number(item.speed || 1).toFixed(2);
      });
      speedCell.append(speed);

      const stateCell = document.createElement('td');
      stateCell.className = 'col-state';
      const badge = document.createElement('span');
      badge.className = 'state-badge is-' + item.state;
      badge.textContent = stateLabels[item.state] || item.state;
      const detail = document.createElement('div');
      detail.className = 'plan-state-detail';
      if (item.state === 'error') detail.textContent = item.error || 'Có lỗi khi tạo.';
      else if (item.state === 'completed' && item.startedAt && item.finishedAt)
        detail.textContent = 'Mất ' + elapsedLabel((new Date(item.finishedAt) - new Date(item.startedAt)) / 1000);
      else if (item.state === 'pending' && item.error) detail.textContent = item.error;
      stateCell.append(badge, detail);

      const resultCell = document.createElement('td');
      resultCell.className = 'col-result';
      const output = item.outputId ? outputs().find(entry => entry.id === item.outputId) : null;
      if (output) {
        const play = makeButton('▶ Nghe', event => playPlanOutput(output.id, event.currentTarget), 'button small-button');
        play.dataset.playOutput = output.id;
        const save = makeButton('Lưu WAV', () => saveOutput(output.id), 'button small-button');
        const length = document.createElement('div');
        length.className = 'plan-meta';
        length.textContent = duration(output.durationSeconds);
        resultCell.append(play, save, length);
      } else resultCell.textContent = item.state === 'completed' ? 'Đã xóa khỏi thư mục' : '—';

      const actionCell = document.createElement('td');
      actionCell.className = 'col-actions';
      const up = makeButton('↑', () => queueAction(item.id, 'up'), 'icon-text-button');
      up.title = 'Lên trên';
      up.dataset.unavailable = String(index === 0);
      const down = makeButton('↓', () => queueAction(item.id, 'down'), 'icon-text-button');
      down.title = 'Xuống dưới';
      down.dataset.unavailable = String(index === items.length - 1);
      actionCell.append(up, down);
      if (item.state === 'error' || item.state === 'completed') {
        const retry = makeButton('↻', () => queueAction(item.id, 'retry'), 'icon-text-button');
        retry.title = item.state === 'error' ? 'Thử lại' : 'Tạo lại';
        actionCell.append(retry);
      }
      const remove = makeButton('✕', () => queueAction(item.id, 'remove'), 'icon-text-button danger');
      remove.title = 'Xóa khỏi kế hoạch (file WAV đã tạo vẫn giữ)';
      remove.dataset.unavailable = String(item.state === 'running');
      actionCell.append(remove);

      row.append(indexCell, scriptCell, voiceCell, speedCell, stateCell, resultCell, actionCell);
      body.append(row);

      if (openEditorId === item.id && !locked) {
        const editorRow = document.createElement('tr');
        editorRow.className = 'plan-editor';
        const cell = document.createElement('td');
        cell.colSpan = 7;
        const area = document.createElement('textarea');
        area.className = 'field';
        area.rows = 8;
        area.value = editorDrafts.get(item.id) ?? '';
        area.setAttribute('aria-label', 'Nội dung kịch bản ' + (index + 1));
        area.addEventListener('input', () => editorDrafts.set(item.id, area.value));
        const actions = document.createElement('div');
        actions.className = 'plan-editor-actions';
        const count = document.createElement('span');
        count.className = 'field-help';
        const updateCount = () => { count.textContent = area.value.length.toLocaleString('vi-VN') + ' ký tự'; };
        area.addEventListener('input', updateCount);
        updateCount();
        actions.append(count,
          makeButton('Hủy', () => { editorDrafts.delete(item.id); openEditor(item.id); }, 'button'),
          makeButton('Lưu nội dung', async () => {
            if (!area.value.trim()) { notify('Nội dung không được để trống.'); return; }
            const result = await patchScript(item.id, { text: area.value });
            if (result) { editorDrafts.delete(item.id); openEditorId = ''; queueSignature = ''; renderQueue(); notify('Đã lưu nội dung kịch bản.'); }
          }, 'button primary'));
        cell.append(area, actions);
        editorRow.append(cell);
        body.append(editorRow);
      }
    });
    renderControls();
  }

  // ---- Voice-use commitment (cam kết). Never pre-ticked: silence is not consent (Luật BVDLCN, Điều 9). ----
  let commitment = null;
  let consentDialogVoiceId = '';

  async function loadCommitment() {
    if (commitment) return;
    try {
      commitment = await api('/api/legal/commitment');
      document.querySelectorAll('[data-commitment-text]').forEach(pre => { pre.textContent = commitment.text; });
      renderControls();
    } catch (error) {
      document.querySelectorAll('[data-commitment-text]').forEach(pre => { pre.textContent = readableError(error); });
    }
  }

  function consentInput(prefix) {
    return { accepted: $(prefix + '-accept').checked, commitmentSha256: commitment?.sha256 || '' };
  }

  function consentReady(prefix) {
    return !!commitment && $(prefix + '-accept').checked;
  }

  function resetConsent(prefix) {
    $(prefix + '-accept').checked = false;
  }

  function wireConsent(prefix) {
    $(prefix + '-accept').addEventListener('change', renderControls);
  }

  const unsignedVoices = () => voices().filter(needsConsent);

  function openConsentDialog(voice) {
    consentDialogVoiceId = voice.id;
    $('consent-dialog-title').firstChild.textContent = 'Ký cam kết cho giọng “';
    $('consent-dialog-voice').textContent = voice.name;
    $('consent-dialog-notice').hidden = true;
    resetConsent('dlg');
    $('consent-dialog').showModal();
    renderControls();
  }

  function clearReferenceAudio() {
    audio.pause();
    audio.removeAttribute('src');
    audio.load();
    referenceAudioId = '';
  }

  function selectVoice(id, focus = false, persist = true) {
    selectedVoiceId = allVoices().some(voice => voice.id === id) ? id : '';
    saveLocal('voiceId', selectedVoiceId);
    if (persist) queueDraftSave();
    renderSelectedVoice();
    renderLibrarySelection();
    renderControls();
    if (focus) $('speech-text').focus();
  }

  function renderSelectedVoice() {
    const voice = currentVoice();
    $('voice-picker').value = selectedVoiceId;
    $('selected-file').hidden = !voice;
    if (voice) {
      $('file-name').textContent = voice.system ? voice.name.replace(/^Microsoft\s+/, '') : voice.name;
      $('file-meta').textContent = voice.system
        ? 'Giọng Microsoft (Windows) · ' + languageName(voice.language) + ' · ' + (voice.gender === 'female' ? 'Nữ' : 'Nam')
        : voice.preset ? 'Giọng có sẵn · ' + (voice.description || 'tổng hợp')
        : duration(voice.durationSeconds) + ' · ' + fileSize(voice.bytes) + ' · Giọng đã lưu' + longReferenceHint(voice.durationSeconds);
      if (referenceAudioId !== voice.id) {
        clearReferenceAudio();
        audio.src = voiceAudioUrl(voice);
        referenceAudioId = voice.id;
        audio.load();
      }
    } else if (referenceAudioId) clearReferenceAudio();
  }

  function renderLibrarySelection() {
    document.querySelectorAll('[data-voice-card]').forEach(card => {
      const chosen = card.dataset.voiceCard === selectedVoiceId;
      card.classList.toggle('chosen', chosen);
      const button = card.querySelector('[data-select-voice]');
      button.textContent = 'Tạo nội dung với giọng này';
      button.setAttribute('aria-pressed', String(chosen));
    });
  }

  function renderVoiceInstall() {
    const install = appState?.voiceInstall || { state: 'idle', message: '' };
    const status = $('voice-install-status');
    status.hidden = !install.message;
    status.textContent = install.message || '';
    status.classList.toggle('is-error', install.state === 'error');
    $('install-vietnamese-voice').disabled = !connected || !!actionBusy || install.state === 'running';
    $('install-vietnamese-voice').textContent = install.state === 'running' ? 'Đang cài…' : 'Cài giọng tiếng Việt';
  }

  function renderConsentBanner() {
    const unsigned = unsignedVoices();
    $('consent-all-banner').hidden = unsigned.length < 1;
    $('consent-all-text').textContent = unsigned.length + ' giọng clone chưa ký cam kết (' + unsigned.map(voice => voice.name).join(', ') +
      ') nên chưa dùng được để tạo nội dung. Giọng có sẵn và giọng Microsoft không cần ký.';
    $('consent-all-open').disabled = !connected || !!actionBusy || isOperating();
  }

  function renderSystemVoices() {
    const list = $('system-voice-list');
    list.replaceChildren();
    const system = systemVoices();
    $('system-voice-hint').hidden = system.some(voice => /^vi/i.test(voice.language));
    renderVoiceInstall();
    if (!system.length) {
      const empty = document.createElement('p');
      empty.className = 'field-help';
      empty.textContent = 'Windows trên máy này chưa có giọng đọc nào hoặc không đọc được danh sách giọng.';
      list.append(empty);
    }
    system.forEach(voice => {
      const row = document.createElement('div');
      row.className = 'system-voice-row';
      row.dataset.voiceCard = voice.id;
      const text = document.createElement('div');
      const name = document.createElement('strong');
      name.textContent = voice.name.replace(/^Microsoft\s+/, '');
      const meta = document.createElement('span');
      meta.textContent = languageName(voice.language) + ' · ' + (voice.gender === 'female' ? 'Nữ' : 'Nam');
      text.append(name, meta);
      const listen = makeButton('Nghe thử', () => playVoice(voice.id), 'button small-button', 'play');
      const choose = makeButton('Tạo nội dung với giọng này', () => { selectVoice(voice.id); showPage('create'); $('speech-text').focus(); }, 'button primary small-button');
      choose.dataset.selectVoice = voice.id;
      row.append(text, listen, choose);
      list.append(row);
    });
  }

  function renderVoices() {
    const signature = JSON.stringify([voices(), systemVoices()]);
    if (signature !== voiceSignature) {
      voiceSignature = signature;
      const picker = $('voice-picker');
      picker.replaceChildren(new Option('Chọn giọng', ''));
      appendVoiceOptions(picker, false);
      renderSystemVoices();
      const library = $('voice-library');
      library.replaceChildren();
      voices().forEach(voice => {
        const card = document.createElement('article');
        card.className = 'card voice-card';
        card.dataset.voiceCard = voice.id;
        const heading = document.createElement('div');
        heading.className = 'voice-card-heading';
        const avatar = document.createElement('div');
        avatar.className = 'voice-avatar';
        avatar.append(icon('wave'));
        const title = document.createElement('h2');
        title.textContent = voice.name;
        heading.append(avatar, title);
        const meta = document.createElement('p');
        meta.className = 'file-meta';
        meta.textContent = duration(voice.durationSeconds) + ' · ' + fileSize(voice.bytes);
        const consentLine = document.createElement('p');
        consentLine.className = 'voice-consent ' + (needsConsent(voice) ? 'is-missing' : 'is-signed');
        consentLine.textContent = voice.preset
          ? 'Giọng có sẵn · tổng hợp bằng AI, không phải giọng người thật'
          : voice.consent
          ? 'Đã đồng ý cam kết sử dụng · ' + dateLabel(voice.consent.acceptedAt)
          : 'Chưa ký cam kết sử dụng — chưa dùng được để tạo nội dung';
        const transcript = document.createElement('p');
        transcript.className = 'voice-transcript';
        transcript.textContent = voice.transcript || 'Chưa có lời chép trong giọng mẫu.';
        const actions = document.createElement('div');
        actions.className = 'voice-card-actions';
        const choose = makeButton('Tạo nội dung với giọng này', () => { selectVoice(voice.id); showPage('create'); $('speech-text').focus(); }, 'button primary');
        choose.dataset.selectVoice = voice.id;
        const listen = makeButton('Nghe', () => playVoice(voice.id), 'button', 'play');
        listen.setAttribute('aria-label', 'Nghe giọng ' + voice.name);
        actions.append(choose, listen);
        if (voice.preset) {
          meta.textContent = (voice.description ? voice.description + ' · ' : '') + duration(voice.durationSeconds);
        } else if (voice.consent) {
          actions.append(makeButton('Xem bản cam kết', () => runAction('open-commitment',
            () => api('/api/voices/' + encodeURIComponent(voice.id) + '/commitment/open', { method: 'POST', body: {} })), 'button'));
        } else {
          choose.dataset.unsigned = 'true';
          actions.append(makeButton('Ký cam kết', () => openConsentDialog(voice), 'button primary'));
        }
        const editDetails = document.createElement('details');
        editDetails.className = 'library-edit';
        const summary = document.createElement('summary');
        summary.textContent = 'Chỉnh sửa tên giọng & lời chép';
        const editForm = document.createElement('form');
        const nameLabel = document.createElement('label');
        nameLabel.className = 'label';
        nameLabel.textContent = 'Tên giọng';
        const nameInput = document.createElement('input');
        nameInput.className = 'field';
        nameInput.required = true;
        nameInput.maxLength = 80;
        nameInput.value = voice.name || '';
        nameInput.setAttribute('aria-label', 'Tên giọng ' + voice.name);
        nameLabel.append(nameInput);
        const transcriptLabel = document.createElement('label');
        transcriptLabel.className = 'label spaced';
        transcriptLabel.textContent = 'Lời chép trong bản thu (không bắt buộc)';
        const transcriptInput = document.createElement('textarea');
        transcriptInput.className = 'field transcript-input';
        transcriptInput.rows = 3;
        transcriptInput.maxLength = 4000;
        transcriptInput.value = voice.transcript || '';
        transcriptInput.setAttribute('aria-label', 'Lời chép trong giọng ' + voice.name);
        transcriptLabel.append(transcriptInput);
        const save = document.createElement('button');
        save.type = 'submit';
        save.className = 'button';
        save.textContent = 'Lưu thay đổi';
        editForm.append(nameLabel, transcriptLabel, save);
        editForm.addEventListener('submit', async event => {
          event.preventDefault();
          const name = nameInput.value.trim();
          if (!name || !editForm.reportValidity()) { nameInput.focus(); return; }
          const result = await runAction('save-voice', () => api('/api/voices/' + encodeURIComponent(voice.id), {
            method: 'PATCH', body: { name, transcript: transcriptInput.value.trim() }
          }));
          if (result) notify('Đã lưu thông tin giọng.');
        });
        editDetails.append(summary, editForm);
        card.append(heading, meta, consentLine, transcript, actions, editDetails);
        library.append(card);
      });
    }
    $('no-saved-voices').hidden = !!voices().length;
    $('library-empty').hidden = !!voices().length;
    if (selectedVoiceId && !currentVoice()) selectVoice('');
    renderSelectedVoice();
    renderLibrarySelection();
  }

  async function playVoice(id) {
    if (referenceAudioId === id && !audio.paused) { audio.pause(); return; }
    if (selectedVoiceId !== id) selectVoice(id);
    if (referenceAudioId !== id) {
      clearReferenceAudio();
      const voice = allVoices().find(item => item.id === id);
      if (!voice) return;
      audio.src = voiceAudioUrl(voice);
      referenceAudioId = id;
    }
    $('output-audio').pause();
    try { await audio.play(); }
    catch { notify('Chưa phát được giọng mẫu. Hãy thử lại hoặc kiểm tra file âm thanh.'); }
  }

  function syncPlayButton() {
    const playing = referenceAudioId === selectedVoiceId && !audio.paused;
    $('play-reference').setAttribute('aria-label', playing ? 'Tạm dừng giọng mẫu' : 'Nghe giọng mẫu');
    $('play-reference').querySelector('use').setAttribute('href', playing ? '#i-pause' : '#i-play');
  }

  // Every generated chunk re-processes the whole reference, so a long sample multiplies CPU time.
  function longReferenceHint(seconds) {
    return Number(seconds) > 12 ? ' · Mẫu dài làm chậm mỗi lượt tạo; nên dùng đoạn 5–10 giây' : '';
  }

  function renderCloneReference() {
    $('clone-reference-preview').hidden = !pendingReference;
    if (pendingReference) {
      $('clone-file-name').textContent = pendingReference.fileName || 'Giọng mẫu';
      $('clone-file-meta').textContent = duration(pendingReference.durationSeconds) + ' · ' + fileSize(pendingReference.bytes) + longReferenceHint(pendingReference.durationSeconds);
    }
    $('select-reference-label').textContent = pendingReference ? 'Chọn bản thu khác' : 'Chọn WAV / MP3';
  }

  function orderedOutputs() {
    return [...outputs()].sort((a, b) => String(b.createdUtc || '').localeCompare(String(a.createdUtc || '')));
  }

  function selectOutput(id) {
    if (!outputs().some(output => output.id === id)) return;
    currentOutputId = id;
    renderCurrentOutput();
  }

  function renderCurrentOutput() {
    const output = currentOutput();
    $('output-empty').hidden = !!output;
    $('output-ready').hidden = !output;
    if (!output) return;
    const voiceName = voices().find(voice => voice.id === output.voiceId)?.name || 'Giọng đã tạo';
    $('output-title').textContent = voiceName;
    $('output-title').title = output.fileName || '';
    $('output-meta').textContent = duration(output.durationSeconds) + ' · ' + fileSize(output.bytes) + ' · ' + (backendNames[output.backend] || output.backend || 'WAV');
    if (outputAudioId !== output.id) {
      $('output-audio').pause();
      $('output-audio').src = mediaUrl('/api/outputs/' + encodeURIComponent(output.id) + '/audio');
      $('output-audio').load();
      outputAudioId = output.id;
    }
    document.querySelectorAll('[data-output-row]').forEach(row => row.classList.toggle('chosen', row.dataset.outputRow === currentOutputId));
  }

  function renderOutputs() {
    const completedId = appState?.job?.state === 'completed' ? appState.job.outputId : '';
    if (completedId && completedId !== lastCompletedOutputId && outputs().some(output => output.id === completedId)) {
      lastCompletedOutputId = completedId;
      currentOutputId = completedId;
    }
    if (!currentOutput()) currentOutputId = orderedOutputs()[0]?.id || '';
    const signature = JSON.stringify(outputs()) + voiceSignature;
    if (signature !== outputSignature) {
      outputSignature = signature;
      const list = $('history-list');
      list.replaceChildren();
      orderedOutputs().slice(0, 12).forEach(output => {
        const row = document.createElement('div');
        row.className = 'history-row';
        row.dataset.outputRow = output.id;
        const copy = document.createElement('div');
        copy.className = 'history-copy';
        const title = document.createElement('strong');
        title.textContent = voices().find(voice => voice.id === output.voiceId)?.name || output.fileName || 'Bản thu';
        const excerpt = document.createElement('p');
        excerpt.textContent = output.text || output.fileName || '';
        const meta = document.createElement('span');
        meta.className = 'file-meta';
        meta.textContent = [dateLabel(output.createdUtc), duration(output.durationSeconds)].filter(Boolean).join(' · ');
        copy.append(title, excerpt, meta);
        const listen = makeButton('Nghe', async () => {
          selectOutput(output.id);
          audio.pause();
          try { await $('output-audio').play(); }
          catch { notify('Chưa phát được bản thu này. Hãy thử lại.'); }
        }, 'button', 'play');
        listen.setAttribute('aria-label', 'Nghe bản thu ' + title.textContent + ' ' + dateLabel(output.createdUtc));
        const save = makeButton('Lưu', () => saveOutput(output.id), 'button', 'download');
        row.append(copy, listen, save);
        list.append(row);
      });
    }
    $('history-card').hidden = !outputs().length;
    renderCurrentOutput();
  }

  function modelStatus() {
    const setup = appState?.setup;
    if (!setup) return 'Đang kiểm tra';
    if (['ready', 'completed'].includes(setup.state)) return 'Sẵn sàng';
    if (setup.state === 'error') return 'Cần kiểm tra';
    if (isActive(setup)) return 'Đang chuẩn bị';
    if (appState?.engine?.running || appState?.engine?.state === 'ready') return 'Sẵn sàng';
    return 'Chưa sẵn sàng';
  }

  function renderStatus() {
    const job = appState?.job;
    const setup = appState?.setup;
    const engine = appState?.engine;
    $('connection-badge').classList.toggle('disconnected', !connected);
    $('connection-text').textContent = !connected ? 'Chưa kết nối ứng dụng' : isOperating() ? 'Đang xử lý trên máy' : 'Xử lý cục bộ';
    $('model-tag').textContent = modelStatus();
    const license = appState?.license;
    const nextCheck = license ? new Date(license.nextCheck).toLocaleDateString('vi-VN') : '';
    $('status-license').textContent = license
      ? (license.message ? license.message + ' · ' : '') + (license.customer || 'Đã kích hoạt') + ' · key …' + license.keyHint +
        ' · mã máy ' + license.machineCode + ' · kiểm tra lại ' + nextCheck
      : 'Bản phát triển (không khóa)';
    $('status-model').textContent = modelStatus();
    $('status-backend').textContent = backendNames[engine?.backend] || backendNames[selectedBackend];
    $('status-engine').textContent = engine?.running ? 'Đang chạy' : engine?.state === 'ready' ? 'Sẵn sàng' : engine?.state === 'error' ? 'Cần kiểm tra' : isActive(engine) ? 'Đang khởi động' : 'Chưa khởi chạy';
    $('status-voices').textContent = voices().length.toLocaleString('vi-VN') + ' giọng';
    $('status-outputs').textContent = outputs().length.toLocaleString('vi-VN') + ' bản thu';
    $('setup-device-status').textContent = engine?.message || (engine?.backend ? 'Thiết bị đang dùng: ' + (backendNames[engine.backend] || engine.backend) : 'App sẽ kiểm tra thiết bị khi chuẩn bị.');
    $('setup-model-status').textContent = setup?.message || modelStatus();

    let operation = null;
    let kind = '';
    if (isActive(job) && isActive(setup) && ['preparing', 'loading'].includes(job.state)) { operation = setup; kind = 'setup'; }
    else if (isActive(job)) { operation = job; kind = 'job'; }
    else if (isActive(setup) || setup?.state === 'error') { operation = setup; kind = 'setup'; }
    else if (job && ['completed', 'error', 'cancelled'].includes(job.state)) { operation = job; kind = 'job'; }
    const visible = !!operation;
    $('operation-status').hidden = !visible;
    if (!visible) return;
    const failure = operation.state === 'error';
    $('operation-status').classList.toggle('is-error', failure);
    $('operation-status').classList.toggle('is-completed', operation.state === 'completed');
    const titles = kind === 'setup'
      ? { preparing: 'Đang chuẩn bị ứng dụng', downloading: 'Đang tải thành phần còn thiếu', checking: 'Đang kiểm tra ứng dụng', installing: 'Đang chuẩn bị thành phần', loading: 'Đang tải mô hình vào bộ nhớ', error: 'Cần kiểm tra phần chuẩn bị' }
      : { preparing: 'Đang chuẩn bị bản thu', loading: 'Đang tải mô hình vào bộ nhớ', generating: 'Đang tạo giọng đọc', running: 'Đang tạo giọng đọc', cancelling: 'Đang dừng tạo bản thu', completed: 'Bản thu đã sẵn sàng', cancelled: 'Đã dừng tạo bản thu', error: 'Chưa tạo được bản thu' };
    const title = titles[operation.state] || 'Đang xử lý';
    const message = operation.message || operation.error || '';
    // Only write changed announcements so polling does not interrupt screen readers.
    if ($('operation-title').textContent !== title) $('operation-title').textContent = title;
    if ($('operation-message').textContent !== message) $('operation-message').textContent = message;
    const progress = $('operation-progress');
    const active = isActive(operation);
    progress.hidden = !active;
    let detail = '';
    if (kind === 'setup' && Number(operation.bytesReceived) > 0) {
      const received = Number(operation.bytesReceived);
      const total = Number(operation.totalBytes);
      if (total > 0) { progress.max = total; progress.value = Math.min(received, total); }
      else progress.removeAttribute('value');
      detail = (operation.component ? operation.component + ' · ' : '') + fileSize(received) + (total > 0 ? ' / ' + fileSize(total) : ' đã tải');
    } else if (kind === 'job' && Number(operation.totalChunks) > 0) {
      const total = Number(operation.totalChunks);
      const complete = Math.max(0, Math.min(Number(operation.completedChunks) || 0, total));
      progress.max = total;
      progress.value = complete;
      detail = complete + ' / ' + total + ' đoạn hoàn tất';
      if (Number(operation.parallelWorkers) > 0) detail += ' · ' + operation.parallelWorkers + ' luồng đồng thời';
      if (operation.effectiveBackend) detail += ' · ' + (backendNames[operation.effectiveBackend] || operation.effectiveBackend);
    } else progress.removeAttribute('value');
    $('operation-detail').hidden = !detail;
    $('operation-detail').textContent = detail;
    $('cancel-job').hidden = !isActive(job);
  }

  async function queueAction(id, action) {
    const result = await runAction('queue-action', () => api('/api/queue/' + encodeURIComponent(id) + '/action',
      { method: 'POST', body: { action } }), $('queue-notice'));
    if (result && action === 'remove') { editorDrafts.delete(id); if (openEditorId === id) openEditorId = ''; }
  }

  function renderControls() {
    const disabled = !connected || !!actionBusy || isOperating();
    document.querySelectorAll('[data-backend]').forEach(button => { button.disabled = disabled; });
    ['new-voice', 'library-add', 'library-add-empty', 'select-reference', 'clone-name', 'clone-transcript', 'voice-picker', 'speed', 'prepare-engine', 'save-settings', 'threads', 'chunk-size', 'inference-steps'].forEach(id => { $(id).disabled = disabled; });
    // The plan stays editable while something is generating: only the script being generated is locked.
    const planDisabled = !connected || !!actionBusy;
    ['plan-voice', 'plan-speed', 'plan-import', 'plan-import-folder', 'plan-run-now'].forEach(id => { $(id).disabled = planDisabled; });
    document.querySelectorAll('[data-runmode] button').forEach(button => { button.disabled = disabled || button.dataset.unavailable === 'true'; });
    $('clone-save').disabled = disabled || !pendingReference || !$('clone-name').value.trim() || $('clone-transcript').value.trim().length < 5 ||
      pendingReference.id === clonedReferenceId || !consentReady('clone');
    ['clone-accept', 'dlg-accept'].forEach(id => { $(id).disabled = disabled; });
    $('consent-dialog-sign').disabled = disabled || !consentReady('dlg');
    $('clone-save-label').textContent = actionBusy === 'clone' ? 'Đang lưu giọng…' : clonedReferenceId && pendingReference?.id === clonedReferenceId ? 'Đã lưu vào thư viện' : 'Clone & lưu vào thư viện';
    $('clone-work-status').hidden = !['select-reference', 'clone'].includes(actionBusy);
    $('clone-work-status').textContent = actionBusy === 'select-reference' ? 'Đang chọn và chuẩn bị bản thu…' : actionBusy === 'clone' ? 'Đang lưu giọng vào thư viện…' : '';
    $('clone-open-library').disabled = !connected || !!actionBusy;
    $('clone-create-content').disabled = disabled || !clonedVoiceId;
    const unsigned = needsConsent(currentVoice());
    $('generate').disabled = disabled || !currentVoice() || unsigned || !$('speech-text').value.trim();
    $('generate-label').textContent = isActive(appState?.job) || actionBusy === 'generate' ? 'Đang tạo…' : 'Tạo giọng đọc';
    $('generate-help').textContent = !connected ? 'Đang chờ kết nối ứng dụng.' : isOperating() ? 'Bạn có thể tiếp tục soạn văn bản trong khi chờ.' : !currentVoice() ? 'Chọn một giọng đã clone trong thư viện.' : unsigned ? 'Giọng này chưa ký cam kết sử dụng. Mở Thư viện giọng và bấm "Ký cam kết".' : !$('speech-text').value.trim() ? 'Nhập nội dung bạn muốn giọng đọc.' : 'Đã sẵn sàng tạo bản thu.';
    $('cancel-job').disabled = !connected || !!actionBusy;
    ['save-output', 'output-folder', 'open-outputs'].forEach(id => { $(id).disabled = !connected || !!actionBusy; });
    document.querySelectorAll('.voice-card-actions button').forEach(button => { button.disabled = disabled; });
    document.querySelectorAll('.library-edit input, .library-edit textarea, .library-edit button').forEach(field => { field.disabled = disabled; });
    document.querySelectorAll('.history-row button').forEach(button => { button.disabled = !connected || !!actionBusy; });
    $('play-reference').disabled = !connected || !currentVoice();
    $('prepare-engine').textContent = appState?.setup?.state === 'error' ? 'Thử chuẩn bị lại' : 'Chuẩn bị / kiểm tra lại';
    $('queue-add').disabled = planDisabled || !currentVoice() || !$('speech-text').value.trim();
    $('queue-add').textContent = editingScriptId ? 'Lưu kịch bản đã sửa' : 'Thêm vào kế hoạch';
    $('queue-cancel-edit').hidden = !editingScriptId;
    $('queue-cancel-edit').disabled = disabled;
    $('script-name').disabled = disabled;
    const queue = appState?.queue;
    const waiting = !!queue?.waiting;
    $('queue-run').disabled = planDisabled || waiting || !(queue?.items || []).some(item => item.state === 'pending');
    $('queue-run').hidden = !!queue?.running;
    $('queue-run').lastChild.textContent = waiting ? 'Sẽ chạy khi bản hiện tại xong' : isOperating() ? 'Chạy sau bản đang tạo' : 'Chạy kế hoạch';
    $('queue-stop').hidden = !appState?.queue?.running;
    $('queue-stop').disabled = !connected || !!actionBusy || appState?.queue?.state === 'stopping';
    document.querySelectorAll('#queue-list button, #queue-list input, #queue-list select, #queue-list textarea').forEach(control => {
      control.disabled = planDisabled || control.dataset.unavailable === 'true' || control.dataset.locked === 'true';
    });
    const items = appState?.queue?.items || [];
    $('plan-add').disabled = planDisabled || !$('plan-voice').value || !$('plan-text').value.trim();
    $('plan-name').disabled = planDisabled;
    $('plan-text').disabled = planDisabled;
    $('plan-clear-completed').disabled = planDisabled || !items.some(item => item.state === 'completed');
    $('plan-clear-all').disabled = planDisabled || !items.some(item => item.state !== 'running');
  }

  function renderState() {
    if (!initializedSettings) {
      initializedSettings = true;
      selectedBackend = Object.hasOwn(backendNames, appState.settings?.backend) ? appState.settings.backend : 'auto';
      selectedVoiceId = allVoices().some(voice => voice.id === getSaved('voiceId')) ? getSaved('voiceId') : allVoices()[0]?.id || '';
    }
    if (!settingsDirty) {
      $('threads').value = appState.settings?.threads ?? 0;
      $('chunk-size').value = appState.settings?.textChunkSize ?? 300;
      $('inference-steps').value = appState.settings?.inferenceSteps ?? 32;
    }
    renderVoices();
    renderOutputs();
    renderBackend();
    fillVoiceSelect($('plan-voice'), allVoices().some(voice => voice.id === $('plan-voice').value) ? $('plan-voice').value : selectedVoiceId);
    renderRunMode();
    renderQueue();
    renderStatus();
    renderVoiceInstall();
    renderConsentBanner();
    renderControls();
  }

  async function fetchState() {
    if (inFlightState) return inFlightState;
    inFlightState = (async () => {
      const abort = new AbortController();
      const timeout = setTimeout(() => abort.abort(), 12000);
      try {
        const nextState = await api('/api/state', { signal: abort.signal });
        if (!nextState || typeof nextState !== 'object') throw new Error('Ứng dụng chưa trả về trạng thái. Hãy thử mở lại CloneVoice.');
        appState = nextState;
        connected = true;
        renderState();
      } finally { clearTimeout(timeout); }
    })();
    try { await inFlightState; }
    finally { inFlightState = null; }
  }

  async function pollState() {
    clearTimeout(pollTimer);
    try {
      await fetchState();
      if (!draftLoaded) await loadDraft();
      if (!commitment) loadCommitment();
      else if (draftUserChanged && !draftSaveInFlight) flushDraft();
    }
    catch (error) {
      connected = false;
      $('connection-badge').classList.add('disconnected');
      $('connection-text').textContent = 'Chưa kết nối ứng dụng';
      $('generate-help').textContent = readableError(error);
      if (!appState) {
        $('operation-status').hidden = false;
        $('operation-status').classList.add('is-error');
        $('operation-title').textContent = 'Chưa kết nối được ứng dụng';
        $('operation-message').textContent = readableError(error);
        $('operation-progress').hidden = true;
      }
      renderControls();
    }
    pollTimer = setTimeout(pollState, isOperating() || actionBusy || appState?.voiceInstall?.state === 'running' ? 1000 : 3000);
  }

  async function runAction(name, action, errorTarget = null) {
    if (actionBusy) return null;
    actionBusy = name;
    renderControls();
    try {
      const result = await action();
      await fetchState();
      return result ?? {};
    } catch (error) {
      const message = readableError(error);
      if (errorTarget) { errorTarget.textContent = message; errorTarget.hidden = false; }
      else notify(message);
      return null;
    } finally {
      actionBusy = '';
      renderControls();
    }
  }

  async function saveOutput(id) {
    await runAction('save-output', async () => {
      const result = await api('/api/outputs/' + encodeURIComponent(id) + '/save', { method: 'POST', body: {} });
      if (!result?.cancelled) notify('Đã lưu bản thu vào vị trí bạn chọn.');
      return result;
    });
  }

  function startNewVoice() {
    if (isOperating() || actionBusy || !connected) return;
    pendingReference = null;
    clonedReferenceId = '';
    clonedVoiceId = '';
    $('clone-name').value = '';
    $('clone-transcript').value = '';
    $('clone-result').hidden = true;
    $('clone-notice').hidden = true;
    $('clone-audio').pause();
    $('clone-audio').removeAttribute('src');
    $('clone-audio').load();
    renderCloneReference();
    renderControls();
    showPage('clone');
    $('select-reference').focus();
  }

  document.querySelectorAll('[data-page]').forEach(button => button.addEventListener('click', () => showPage(button.dataset.page, true)));
  ['new-voice', 'library-add', 'library-add-empty'].forEach(id => $(id).addEventListener('click', startNewVoice));
  $('voice-picker').addEventListener('change', () => selectVoice($('voice-picker').value));
  $('speech-text').value = getSaved('draft');
  $('speech-text').addEventListener('input', () => { updateCounter(); queueDraftSave(); });
  $('clear-text').addEventListener('click', () => { $('speech-text').value = ''; updateCounter(); queueDraftSave(); $('speech-text').focus(); });
  $('example-text').addEventListener('click', () => {
    if ($('speech-text').value.trim()) { notify('Hãy xóa nội dung hiện tại trước khi dùng văn bản mẫu.'); return; }
    $('speech-text').value = 'Xin chào! Hôm nay, tôi muốn kể bạn nghe một câu chuyện nhỏ. Chỉ cần một giọng nói quen thuộc, những dòng chữ cũng có thể trở nên gần gũi hơn.';
    updateCounter();
    queueDraftSave();
    $('speech-text').focus();
  });
  const savedSpeed = Number(getSaved('speed', '1'));
  $('speed').value = Number.isFinite(savedSpeed) && savedSpeed >= 0.8 && savedSpeed <= 1.2 ? savedSpeed : 1;
  $('speed-value').value = Number($('speed').value).toFixed(2) + '×';
  $('speed').addEventListener('input', () => {
    $('speed-value').value = Number($('speed').value).toFixed(2) + '×';
    saveLocal('speed', $('speed').value);
    queueDraftSave();
  });
  ['clone-name', 'clone-transcript'].forEach(id => $(id).addEventListener('input', () => {
    clonedReferenceId = '';
    $('clone-result').hidden = true;
    $('clone-notice').hidden = true;
    renderControls();
  }));
  $('select-reference').addEventListener('click', async () => {
    $('clone-notice').hidden = true;
    const result = await runAction('select-reference', () => api('/api/reference/select', { method: 'POST', body: {} }), $('clone-notice'));
    if (!result || result.cancelled || !result.reference?.id) return;
    pendingReference = result.reference;
    clonedReferenceId = '';
    clonedVoiceId = '';
    $('clone-result').hidden = true;
    if (!$('clone-name').value.trim()) $('clone-name').value = (pendingReference.fileName || 'Giọng của tôi').replace(/\.(wav|mp3)$/i, '').slice(0, 80);
    $('clone-audio').pause();
    $('clone-audio').src = mediaUrl('/api/reference/' + encodeURIComponent(pendingReference.id) + '/audio');
    $('clone-audio').load();
    renderCloneReference();
    renderControls();
  });
  $('clone-save').addEventListener('click', async () => {
    if (!pendingReference) return;
    const name = $('clone-name').value.trim();
    if (!name) { $('clone-name').focus(); return; }
    $('clone-notice').hidden = true;
    const referenceId = pendingReference.id;
    if (!consentReady('clone')) { notify('Hãy tích chọn đồng ý bản cam kết trước khi lưu giọng.'); return; }
    const consent = consentInput('clone');
    const result = await runAction('clone', () => api('/api/voices/clone', { method: 'POST', body: {
      referenceId, name, transcript: $('clone-transcript').value.trim(), consent
    } }), $('clone-notice'));
    if (!result?.voice?.id) return;
    resetConsent('clone');
    pendingReference = null;
    clonedReferenceId = '';
    clonedVoiceId = result.voice.id;
    $('clone-audio').pause();
    $('clone-audio').removeAttribute('src');
    $('clone-audio').load();
    $('clone-name').value = '';
    $('clone-transcript').value = '';
    $('clone-result-name').textContent = result.voice.name || name;
    $('clone-result').hidden = false;
    renderCloneReference();
    renderControls();
  });
  wireConsent('clone');
  wireConsent('dlg');
  $('consent-dialog-cancel').addEventListener('click', () => $('consent-dialog').close());
  $('consent-all-open').addEventListener('click', () => {
    const unsigned = unsignedVoices();
    if (!unsigned.length) return;
    openConsentDialog({ id: '*', name: unsigned.map(voice => voice.name).join(', ') });
    $('consent-dialog-title').firstChild.textContent = 'Ký cam kết cho ' + unsigned.length + ' giọng “';
  });
  $('consent-dialog-sign').addEventListener('click', async () => {
    if (!consentReady('dlg') || !consentDialogVoiceId) return;
    const consent = consentInput('dlg');
    const path = consentDialogVoiceId === '*' ? '/api/voices/consent-all' : '/api/voices/' + encodeURIComponent(consentDialogVoiceId) + '/consent';
    const result = await runAction('sign-consent', () => api(path, { method: 'POST', body: { consent } }), $('consent-dialog-notice'));
    if (!result) return;
    $('consent-dialog').close();
    notify(Number.isInteger(result.signed) ? 'Đã ký cam kết cho ' + result.signed + ' giọng. Các giọng đã sẵn sàng để tạo nội dung.' : 'Đã ký cam kết. Giọng đã sẵn sàng để tạo nội dung.');
  });
  $('install-vietnamese-voice').addEventListener('click', async () => {
    const result = await runAction('install-voice', () => api('/api/system-voices/install-vietnamese', { method: 'POST', body: {} }));
    if (result) notify('Hãy bấm "Có" khi Windows hỏi quyền quản trị để cài giọng tiếng Việt.');
  });
  $('open-speech-settings').addEventListener('click', () => runAction('speech-settings',
    () => api('/api/open-speech-settings', { method: 'POST', body: {} })));
  $('clone-open-library').addEventListener('click', () => showPage('voices', true));
  $('clone-create-content').addEventListener('click', () => {
    if (!clonedVoiceId) return;
    selectVoice(clonedVoiceId);
    showPage('create');
    $('speech-text').focus();
  });
  $('play-reference').addEventListener('click', () => { if (currentVoice()) playVoice(selectedVoiceId); });
  ['play', 'pause', 'ended'].forEach(eventName => audio.addEventListener(eventName, syncPlayButton));
  audio.addEventListener('error', () => { if (referenceAudioId) notify('Chưa nghe được giọng mẫu. Hãy kiểm tra bản thu rồi thử lại.'); });
  audio.addEventListener('play', () => $('clone-audio').pause());
  $('clone-audio').addEventListener('play', () => { audio.pause(); $('output-audio').pause(); });
  $('clone-audio').addEventListener('error', () => { if (pendingReference) notify('Chưa nghe được bản thu đã chọn. Hãy chọn lại file hoặc kiểm tra bản thu.'); });
  $('output-audio').addEventListener('play', () => { audio.pause(); $('clone-audio').pause(); });
  $('output-audio').addEventListener('error', () => { if (outputAudioId) notify('Chưa nghe được bản thu. Bạn có thể lưu WAV để kiểm tra.'); });

  document.querySelectorAll('[data-backend]').forEach(button => button.addEventListener('click', async () => {
    const backend = button.dataset.backend;
    const result = await runAction('backend', () => api('/api/settings', { method: 'POST', body: settingsBody({ backend }) }));
    if (result) { selectedBackend = backend; renderState(); notify('Đã chọn ' + backendNames[backend] + '.'); }
  }));
  $('generate').addEventListener('click', async () => {
    const voice = currentVoice();
    const text = $('speech-text').value.trim();
    if (!voice || !text) return;
    $('generation-notice').hidden = true;
    const result = await runAction('generate', () => api('/api/generate', { method: 'POST', body: {
      voiceId: voice.id, text, speed: Number($('speed').value), backend: selectedBackend, parallelism: currentParallelism()
    } }), $('generation-notice'));
    if (result) { renderState(); clearTimeout(pollTimer); pollTimer = setTimeout(pollState, 1000); }
  });
  $('queue-add').addEventListener('click', async () => {
    const voice = currentVoice();
    const text = $('speech-text').value.trim();
    if (!voice || !text) return;
    const name = $('script-name').value.trim();
    const result = await runAction('queue-add', () => api('/api/queue/bulk', { method: 'POST', body: {
      voiceId: voice.id, speed: Number($('speed').value), items: [{ name, text }]
    } }), $('generation-notice'));
    if (!result) return;
    $('script-name').value = '';
    $('speech-text').value = '';
    updateCounter();
    queueDraftSave();
    const waiting = (appState?.queue?.items || []).filter(item => item.state === 'pending').length;
    notify('Đã thêm vào Kế hoạch (' + waiting + ' kịch bản đang chờ). Mở mục Kế hoạch để chạy.');
    $('script-name').focus();
  });
  $('queue-cancel-edit').addEventListener('click', () => renderControls());
  $('plan-text').addEventListener('input', renderPlanTextCount);
  $('plan-voice').addEventListener('change', renderControls);
  $('plan-import').addEventListener('click', () => $('plan-import-file').click());
  $('plan-import-folder').addEventListener('click', () => $('plan-import-dir').click());
  ['plan-import-file', 'plan-import-dir'].forEach(id => $(id).addEventListener('change', async () => {
    const files = [...$(id).files];
    $(id).value = '';
    await importPlanFiles(files);
  }));
  $('plan-add').addEventListener('click', async () => {
    const text = $('plan-text').value.trim();
    if (!text) { $('plan-text').focus(); return; }
    const result = await addPlanScripts([{ name: $('plan-name').value.trim(), text }], $('queue-notice'));
    if (!result) return;
    $('plan-name').value = '';
    $('plan-text').value = '';
    renderPlanTextCount();
    notify('Đã thêm kịch bản vào bảng' + planRunNote(result) + ' Bạn có thể nhập kịch bản tiếp theo.');
    $('plan-name').focus();
  });
  $('plan-clear-completed').addEventListener('click', async () => {
    const result = await runAction('plan-clear', () => api('/api/queue/clear', { method: 'POST', body: { scope: 'completed' } }), $('queue-notice'));
    if (result) notify('Đã xóa ' + result.removed + ' mục đã xong khỏi bảng. File WAV vẫn ở Bản thu gần đây.');
  });
  $('plan-clear-all').addEventListener('click', async () => {
    if (!confirm('Xóa toàn bộ kịch bản khỏi bảng kế hoạch? File WAV đã tạo vẫn được giữ.')) return;
    editorDrafts.clear();
    openEditorId = '';
    await runAction('plan-clear', () => api('/api/queue/clear', { method: 'POST', body: { scope: 'all' } }), $('queue-notice'));
  });
  $('plan-audio').addEventListener('ended', () => document.querySelectorAll('[data-play-output]').forEach(item => { item.textContent = '▶ Nghe'; }));
  $('plan-audio').addEventListener('pause', () => document.querySelectorAll('[data-play-output]').forEach(item => { item.textContent = '▶ Nghe'; }));
  $('queue-run').addEventListener('click', async () => {
    $('queue-notice').hidden = true;
    const result = await runAction('queue-run', () => api('/api/queue/run', { method: 'POST', body: {} }), $('queue-notice'));
    if (result?.status === 'waiting') notify('Kế hoạch sẽ tự chạy khi bản đang tạo xong.');
    if (result) { clearTimeout(pollTimer); pollTimer = setTimeout(pollState, 1000); }
  });
  $('queue-stop').addEventListener('click', () => runAction('queue-stop',
    () => api('/api/cancel', { method: 'POST', body: {} }), $('queue-notice')));
  $('cancel-job').addEventListener('click', () => runAction('cancel', () => api('/api/cancel', { method: 'POST', body: {} })));
  $('prepare-engine').addEventListener('click', async () => {
    const result = await runAction('prepare', () => api('/api/setup', { method: 'POST', body: { backend: selectedBackend, parallelism: currentParallelism() } }));
    if (result) renderState();
    clearTimeout(pollTimer);
    pollTimer = setTimeout(pollState, 1000);
  });
  ['threads', 'chunk-size', 'inference-steps'].forEach(id => $(id).addEventListener('input', () => { settingsDirty = true; $('settings-save-status').textContent = 'Có thay đổi chưa lưu'; }));
  $('settings-form').addEventListener('submit', async event => {
    event.preventDefault();
    if (!$('settings-form').reportValidity()) return;
    const result = await runAction('settings', () => api('/api/settings', { method: 'POST', body: settingsBody({
      threads: Number($('threads').value),
      textChunkSize: Number($('chunk-size').value),
      inferenceSteps: Number($('inference-steps').value)
    }) }));
    if (result) { settingsDirty = false; $('settings-save-status').textContent = 'Đã lưu'; renderState(); }
  });
  $('save-output').addEventListener('click', () => { if (currentOutput()) saveOutput(currentOutputId); });
  ['open-outputs', 'output-folder'].forEach(id => $(id).addEventListener('click', () => runAction('open-outputs', () => api('/api/open-outputs', { method: 'POST', body: {} }))));
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) { clearTimeout(pollTimer); pollState(); }
  });
  window.addEventListener('pagehide', () => {
    if (draftLoaded && connected && draftUserChanged) {
      api('/api/draft', { method: 'PUT', body: draftSnapshot(), keepalive: true }).catch(() => {});
    }
  });
  updateCounter();
  renderBackend();
  renderControls();
  pollState();
})();
