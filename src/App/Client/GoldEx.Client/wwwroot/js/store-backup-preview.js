// Same-origin requests always go through the store-resolution and authorization middleware.
async function request(path, options = {}) {
    const response = await fetch('/api/store-backups/' + path, {
        ...options, credentials: 'same-origin', cache: 'no-store',
        headers: { 'X-Requested-With': 'XMLHttpRequest', ...options.headers }
    });
    if (!response.ok || response.redirected) throw new Error('GEX_BACKUP_HTTP_' + (response.redirected ? 401 : response.status));
    return response;
}
export async function getStatus() {
    return (await request('status')).json();
}
export async function download(storeId, archiveName) {
    const response = await request('download?expectedStoreId=' + encodeURIComponent(storeId) + (archiveName ? '&archiveName=' + encodeURIComponent(archiveName) : ''));
    if (response.headers.get('content-type')?.split(';')[0] !== 'application/octet-stream')
        throw new Error('Unexpected backup format');
    const blob = await response.blob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = archiveName || 'goldex-' + storeId + '-' + new Date().toISOString().replace(/[:.]/g, '-') + '.gexbackup';
    document.body.append(link);
    try { link.click(); } finally { link.remove(); setTimeout(() => URL.revokeObjectURL(url), 1000); }
    return { size: blob.size, downloadedAt: new Date().toISOString() };
}
export async function inspect(stream, fileName, storeId) {
    const data = new FormData();
    data.append('file', new Blob([await stream.arrayBuffer()]), fileName);
    data.append('expectedStoreId', storeId);
    return (await request('inspect', { method: 'POST', body: data })).json();
}