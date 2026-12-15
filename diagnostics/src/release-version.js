const releaseUrl = 'https://api.github.com/repos/Gladn/Cega-Company/releases/latest'
const checkInterval = 90_000
export const versionPattern = /^(0|[1-9]\d{0,5})\.(\d{1,6})$/

export function createLatestVersionLookup(fetchRelease = fetch, now = Date.now) {
  let version = null
  let etag = null
  let expiresAt = 0
  let request

  async function refresh() {
    let verified = null
    try {
      const headers = { accept: 'application/vnd.github+json', 'user-agent': 'CEGA-Company-Diagnostics', 'cache-control': 'no-cache' }
      if (etag) headers['if-none-match'] = etag
      const response = await fetchRelease(releaseUrl, { headers, signal: AbortSignal.timeout(5000) })
      if (response.status === 304) verified = version
      else if (response.ok) {
        const release = await response.json()
        const candidate = typeof release.tag_name === 'string' && release.tag_name.startsWith('v')
          ? release.tag_name.slice(1) : ''
        if (versionPattern.test(candidate) && release.draft === false && release.prerelease === false) {
          version = candidate
          etag = response.headers.get('etag')
          verified = version
        }
      }
    } catch { /* A failed lookup pauses diagnostic writes until the next check. */ }
    expiresAt = now() + checkInterval
    return verified
  }

  let cached = null
  return async () => {
    if (now() < expiresAt) return cached
    request ??= refresh().then(result => { cached = result; return cached }).finally(() => { request = null })
    return request
  }
}

export function compareVersions(first, second) {
  const [firstMajor, firstMinor] = first.split('.').map(Number)
  const [secondMajor, secondMinor] = second.split('.').map(Number)
  return firstMajor - secondMajor || firstMinor - secondMinor
}
