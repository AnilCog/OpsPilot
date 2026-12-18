// Only known in-app destinations may be restored after authentication.
export function safeReturnPath(value) {
  if (typeof value !== 'string') return '/projects';
  return /^\/(?:projects(?:\/\d+\/members)?|tasks|issues|risks|governance|releases|dashboard|learning|admin\/users)(?:\?[^#]*)?(?:#.*)?$/.test(value) ? value : '/projects';
}
