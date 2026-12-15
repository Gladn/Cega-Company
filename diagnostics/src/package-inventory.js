import { createHash } from 'node:crypto'
import yauzl from 'yauzl'
import { versionPattern } from './release-version.js'

const packageId = /^[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+$/

function packageKey(ids) {
  if (!ids.length || new Set(ids).size !== ids.length || ids.some(id => !packageId.test(id)))
    throw new Error('invalid_package_inventory')
  return createHash('sha256').update([...ids].sort().join('\n')).digest('hex')
}

export async function inspectPackageArchive(file) {
  const zip = await new Promise((resolve, reject) => {
    yauzl.open(file, { lazyEntries: true, strictFileNames: true }, (error, archive) => error ? reject(error) : resolve(archive))
  })
  return new Promise((resolve, reject) => {
    const ids = []
    zip.once('error', reject)
    zip.once('end', () => {
      try { resolve({ lockHash: packageKey(ids), packageCount: ids.length }) }
      catch (error) { reject(error) }
    })
    zip.on('entry', entry => {
      const match = /^package-cache\/(.+)\.zip$/.exec(entry.fileName)
      if (!match || !packageId.test(match[1]) || (entry.generalPurposeBitFlag & 1)
        || entry.uncompressedSize < 1 || entry.uncompressedSize > 2 * 1024 ** 3) {
        zip.close()
        reject(new Error('invalid_package_entry'))
        return
      }
      ids.push(match[1])
      zip.readEntry()
    })
    zip.readEntry()
  })
}

export function createLatestPackageLookup(latestVersion, fetchLock = fetch) {
  let cached
  return async () => {
    const version = await latestVersion()
    if (!versionPattern.test(version ?? '')) return null
    if (!cached || cached.version !== version) {
      const url = `https://raw.githubusercontent.com/Gladn/Cega-Company/v${version}/app/MODS-LOCK.txt`
      const promise = (async () => {
        try {
          const response = await fetchLock(url, { signal: AbortSignal.timeout(5000) })
          if (!response.ok) throw new Error('release_lock_unavailable')
          const ids = (await response.text()).split(/\r?\n/).map(line => line.trim())
            .filter(line => line && !/^Y4NGZ313-Y4NGZContent-/i.test(line))
          return { version, lockHash: packageKey(ids), packageCount: ids.length }
        } catch {
          if (cached?.version === version) cached = undefined
          return null
        }
      })()
      cached = { version, promise }
    }
    return cached.promise
  }
}
