export function collectionAt(x, y) {
    return document.elementFromPoint(x, y)?.closest('[data-collection-id]')?.dataset.collectionId ?? null;
}
