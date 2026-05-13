let connection = null;
let isDownloading = false;
let hasCompleted = false;

function byId(name) { return document.getElementById(name); }

function showProgress(status) {
    byId('progressSection').style.display = 'block';
    byId('downloadBtn').disabled = true;
    byId('cancelBtn').style.display = 'inline-block';
    byId('statusText').innerHTML = '<i class="bi bi-arrow-repeat me-1 spinner"></i> ' + (status || 'Initializing...');
}

function clearProgressVisual() {
    byId('progressSection').style.display = 'none';
    byId('completeSection').style.display = 'none';
    byId('errorSection').style.display = 'none';
    byId('previewSection').style.display = 'none';
    byId('progressBar').style.width = '0%';
    byId('progressBar').className = 'progress-bar progress-bar-striped progress-bar-animated';
    byId('percentText').textContent = '0%';
    byId('speedText').textContent = '';
    byId('etaText').textContent = '';
    byId('statusText').textContent = '';
}

function hideProgress() {
    clearProgressVisual();
    byId('downloadBtn').disabled = false;
    byId('cancelBtn').style.display = 'none';
    hasCompleted = false;
}

function formatFileSize(bytes) {
    for (var u = ['B','KB','MB','GB'], i = 0; bytes >= 1024 && i < 3; i++) bytes /= 1024;
    return bytes.toFixed(i > 0 ? 1 : 0) + ' ' + u[i];
}

function getFileExtension(filename) {
    var idx = filename.lastIndexOf('.');
    return idx >= 0 ? filename.substring(idx + 1).toLowerCase() : '';
}
function isVideoExt(ext) { return ['mp4', 'webm', 'mkv', 'avi', 'mov'].indexOf(ext) != -1; }
function isAudioExt(ext) { return ['mp3', 'wav', 'aac', 'ogg', 'flac', 'm4a'].indexOf(ext) != -1; }

function showUrlError(message, timeout) {
    byId('urlInput').focus();
    byId('urlInput').classList.add('is-invalid');
    var errEl = byId('urlError');
    if (!errEl) {
        errEl = document.createElement('div');
        errEl.id = 'urlError';
        errEl.className = 'invalid-feedback d-block mb-2 small';
        byId('urlInput').parentNode.appendChild(errEl);
    }
    errEl.textContent = message;
    setTimeout(function () {
        byId('urlInput').classList.remove('is-invalid');
        if (errEl) errEl.style.display = 'none';
    }, timeout);
}

function showToast(message, type) {
    type = type || 'danger';
    var container = byId('toastContainer');
    var id = 'toast-' + Date.now();
    var html = '<div id="' + id + '" class="toast align-items-center text-bg-' + type + ' border-0 mb-2" role="alert">' +
        '<div class="d-flex"><div class="toast-body"><i class="bi bi-' + (type === 'success' ? 'check-circle-fill' : 'exclamation-triangle-fill') + ' me-2"></i>' + message + '</div>' +
        '<button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button></div></div>';
    container.innerHTML += html;
    var el = byId(id);
    var toast = new bootstrap.Toast(el, { autohide: true, delay: 5000 });
    toast.show();
    el.addEventListener('hidden.bs.toast', function () { el.remove(); });
}

function escapeHtml(text) {
    var div = document.createElement('div');
    div.appendChild(document.createTextNode(text));
    return div.innerHTML;
}

async function cancelDownload() {
    if (connection) {
        try {
            await connection.invoke('CancelDownload');
        } catch (e) { }
        await connection.stop();
    }
    hideProgress();
}

var previewTimeout = null;
var selectedCustomFormat = null;

function renderFormats(formats) {
    var select = byId('formatSelect');
    select.innerHTML = '<option value="">— Select a format —</option>';
    if (!formats || formats.length === 0) return;

    function appendGroup(label, prefix, list) {
        if (!list.length) return;
        var group = document.createElement('optgroup');
        group.label = label;
        list.forEach(function (f) {
            var label = (f.resolution || f.formatId) + ' \u00B7 ' + f.extension;
            if (f.fileSize) label += ' \u00B7 ' + f.fileSize;
            var opt = document.createElement('option');
            opt.value = prefix + ':' + f.formatId;
            opt.textContent = label;
            opt.dataset.ext = f.extension;
            group.appendChild(opt);
        });
        select.appendChild(group);
    }

    appendGroup('Video', 'v', formats.filter(function (f) { return !f.isAudioOnly; }));
    appendGroup('Audio', 'a', formats.filter(function (f) { return f.isAudioOnly; }));

    select.addEventListener('change', function () {
        selectedCustomFormat = this.value || null;
    });
}

function onUrlChange() {
    var url = byId('urlInput').value.trim();
    clearProgressVisual();
    byId('downloadBtn').disabled = false;
    byId('cancelBtn').style.display = 'none';
    byId('downloadBtn').innerHTML = '<i class="bi bi-download me-2"></i>Download';
    hasCompleted = false;
    byId('previewCard').style.display = 'none';
    byId('customFormatSection').style.display = 'none';
    byId('playlistBadge').style.display = 'none';
    selectedCustomFormat = null;

    if (previewTimeout) clearTimeout(previewTimeout);
    if (!url) return;

    try { new URL(url); } catch { return; }

    previewTimeout = setTimeout(async function () {
        try {
            var resp = await fetch('/Home/GetPreview?url=' + encodeURIComponent(url));
            if (!resp.ok) { showUrlError('Unsupported URL or no formats found', 4000); return; }
            var data = await resp.json();
            if (!data.title) return;
            byId('previewTitle').textContent = data.title;
            byId('previewThumb').src = data.thumbnail || '';
            byId('previewThumbWrap').style.display = data.thumbnail ? 'block' : 'none';
            byId('previewCard').style.display = 'block';

            if (data.isPlaylist) {
                byId('customFormatSection').style.display = 'none';
                byId('playlistBadge').style.display = 'flex';
                byId('playlistCount').textContent = data.playlistCount + ' videos';
            } else {
                renderFormats(data.formats);
                byId('customFormatSection').style.display = data.formats && data.formats.length ? 'block' : 'none';
                byId('playlistBadge').style.display = 'none';
            }
        } catch (e) { }
    }, 800);
}

function applyTheme(theme) {
    var html = document.documentElement;
    var isDark = theme === 'midnight';
    html.setAttribute('data-bs-theme', isDark ? 'dark' : 'light');
    html.setAttribute('data-theme', theme);
}

function toggleTheme() {
    var current = localStorage.getItem('theme') || 'midnight';
    var next = current === 'midnight' ? 'light' : 'midnight';
    localStorage.setItem('theme', next);
    applyTheme(next);
    var btn = byId('themeToggle');
    var icons = {
        midnight: '<i class="bi bi-moon-fill"></i>',
        light: '<i class="bi bi-sun-fill"></i>'
    };
    btn.innerHTML = icons[next] || icons.midnight;
}

function renderQueue(queue) {
    var section = byId('queueSection');
    var list = byId('queueList');
    if (!queue || queue.length === 0) {
        section.style.display = 'none';
        return;
    }
    section.style.display = 'block';
    list.innerHTML = queue.map(function (item) {
        var statusBadge = '';
        var barHtml = '';
        if (item.status === 'queued') statusBadge = '<span class="queue-badge queue-queued">Queued</span>';
        else if (item.status === 'downloading') {
            statusBadge = '<span class="queue-badge queue-downloading">Downloading</span>';
            barHtml = '<div class="progress queue-progress"><div class="progress-bar" style="width:' + item.percent + '%"></div></div>';
        }
        else if (item.status === 'completed') statusBadge = '<span class="queue-badge queue-done">Done</span>';
        else if (item.status === 'failed') statusBadge = '<span class="queue-badge queue-failed">Failed</span>';
        else if (item.status === 'cancelled') statusBadge = '<span class="queue-badge queue-failed">Cancelled</span>';

        var displayTitle = item.title || item.url;
        if (displayTitle.length > 50) displayTitle = displayTitle.substring(0, 50) + '...';

        return '<div class="queue-item">' +
            '<div class="queue-item-info">' +
            '<span class="queue-item-title" title="' + escapeHtml(item.url) + '">' + escapeHtml(displayTitle) + '</span>' +
            statusBadge +
            '</div>' +
            barHtml +
            '</div>';
    }).join('');
}

async function startDownload() {
    var url = byId('urlInput').value.trim();
    if (!url) {
        byId('urlInput').focus();
        byId('urlInput').classList.add('is-invalid');
        setTimeout(function () { byId('urlInput').classList.remove('is-invalid'); }, 2000);
        return;
    }

    try {
        new URL(url);
    } catch {
        showUrlError('Please enter a valid URL (e.g. https://youtube.com/watch?v=...)', 3000);
        return;
    }

    var previewCard = byId('previewCard');
    if (previewCard.style.display === 'none') {
        showUrlError('Wait for video preview to load, then select a format', 3000);
        return;
    }
    var isPlaylist = byId('playlistBadge').style.display !== 'none';
    if (!isPlaylist && !selectedCustomFormat) {
        showUrlError('Select a format from the list above', 3000);
        return;
    }
    if (hasCompleted && !confirm('A previous download is complete. Start a new download? This will clear the current progress.')) {
        return;
    }

    var format = isPlaylist ? 'best' : selectedCustomFormat;

    hideProgress();
    showProgress('Starting...');
    isDownloading = true;

    try {
        if (connection) {
            try { await connection.stop(); } catch (e) { }
        }

        connection = new signalR.HubConnectionBuilder()
            .withUrl('/downloadHub')
            .withAutomaticReconnect()
            .build();

        connection.on('DownloadProgress', function (data) {
            byId('progressBar').style.width = data.percent + '%';
            byId('percentText').textContent = data.percent.toFixed(1) + '%';
            byId('statusText').innerHTML =
                data.status === 'finished'
                    ? '<i class="bi bi-arrow-repeat me-1 spinner"></i> Processing...'
                    : '<i class="bi bi-arrow-repeat me-1 spinner"></i> Downloading...';
            if (data.speed) byId('speedText').textContent = data.speed;
            if (data.eta) byId('etaText').textContent = 'ETA: ' + data.eta;
        });

        connection.on('DownloadComplete', async function (data) {
            byId('progressBar').style.width = '100%';
            byId('progressBar').className = 'progress-bar bg-success';
            byId('percentText').textContent = '100%';
            byId('statusText').innerHTML = '<i class="bi bi-check-circle-fill me-1" style="color: var(--success);"></i> Complete!';
            byId('speedText').textContent = '';
            byId('etaText').textContent = '';
            byId('completeSection').style.display = 'block';
            byId('cancelBtn').style.display = 'none';

            byId('fileNameText').innerHTML = '<i class="bi bi-file-earmark me-1"></i>' + data.fileName;
            byId('fileSizeText').innerHTML = '<i class="bi bi-hdd-stack"></i> ' + formatFileSize(data.fileSize || 0);

            hasCompleted = true;
            isDownloading = false;

            var a = document.createElement('a');
            a.href = data.downloadUrl;
            a.download = data.fileName;
            a.style.display = 'none';
            document.body.appendChild(a);
            a.click();
            document.body.removeChild(a);

            var ext = getFileExtension(data.fileName);
            var previewSection = byId('previewSection');
            var mediaPreview = byId('mediaPreview');

            if (data.isVideo && isVideoExt(ext)) {
                previewSection.style.display = 'block';
                mediaPreview.innerHTML = '<video controls preload="metadata"><source src="' + data.downloadUrl + '" type="video/mp4">Your browser does not support video.</video>';
            } else if (isAudioExt(ext)) {
                previewSection.style.display = 'block';
                mediaPreview.innerHTML = '<audio controls preload="metadata"><source src="' + data.downloadUrl + '">Your browser does not support audio.</audio>';
            } else {
                previewSection.style.display = 'none';
                mediaPreview.innerHTML = '';
            }

            try { connection.stop(); } catch (e) { }
            byId('downloadBtn').disabled = false;
        });

        connection.on('DownloadError', function (message) {
            byId('errorSection').style.display = 'block';
            byId('errorText').innerHTML = '<i class="bi bi-exclamation-triangle-fill me-1"></i> ' + message;
            byId('progressBar').className = 'progress-bar bg-danger';
            byId('cancelBtn').style.display = 'none';
            isDownloading = false;
            byId('downloadBtn').disabled = false;
            showToast(message, 'danger');
            try { connection.stop(); } catch (e) { }
        });

        connection.on('QueueUpdate', function (queue) {
            renderQueue(queue);
        });

        connection.onclose(function () {
            if (isDownloading) {
                byId('downloadBtn').disabled = false;
                byId('cancelBtn').style.display = 'none';
            }
            isDownloading = false;
        });

        await connection.start();
        await connection.invoke('StartDownload', url, format);

        var queue = await connection.invoke('GetQueue');
        renderQueue(queue);

    } catch (err) {
        if (err.message && err.message.includes('closed')) { return; }
        byId('errorSection').style.display = 'block';
        byId('errorText').innerHTML = '<i class="bi bi-exclamation-triangle-fill me-1"></i> ' + err.message;
        isDownloading = false;
        byId('downloadBtn').disabled = false;
        byId('cancelBtn').style.display = 'none';
    }
}

document.addEventListener('DOMContentLoaded', function () {
    var savedTheme = localStorage.getItem('theme') || 'midnight';
    applyTheme(savedTheme);
    var themeBtn = byId('themeToggle');
    if (themeBtn) {
        var icons = {
            midnight: '<i class="bi bi-moon-fill"></i>',
            light: '<i class="bi bi-sun-fill"></i>'
        };
        themeBtn.innerHTML = icons[savedTheme] || icons.midnight;
    }

    byId('urlInput').addEventListener('input', onUrlChange);
    byId('urlInput').addEventListener('keydown', function (e) {
        if (e.key === 'Enter') startDownload();
    });

    var dropArea = byId('urlInput');
    dropArea.addEventListener('dragover', function (e) { e.preventDefault(); this.classList.add('is-invalid'); });
    dropArea.addEventListener('dragleave', function () { this.classList.remove('is-invalid'); });
    dropArea.addEventListener('drop', function (e) {
        e.preventDefault();
        this.classList.remove('is-invalid');
        var text = e.dataTransfer.getData('text');
        if (text) {
            this.value = text;
            onUrlChange();
        }
    });
});
