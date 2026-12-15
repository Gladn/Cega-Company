import assert from 'node:assert/strict'
import test from 'node:test'
import { createLatestVersionLookup } from '../src/release-version.js'

test('checks GitHub once per cache period and pauses writes when verification fails', async () => {
  let time = 0
  let requests = 0
  let tag = 'v1.86'
  let status = 200
  const latest = createLatestVersionLookup(async (_, { headers }) => {
    requests++
    if (status === 304) {
      assert.equal(headers['if-none-match'], '"first"')
      return new Response(null, { status })
    }
    return new Response(JSON.stringify({ tag_name: tag, draft: false, prerelease: false }), {
      status, headers: { etag: '"first"' }
    })
  }, () => time)
  assert.deepEqual(await Promise.all([latest(), latest()]), ['1.86', '1.86'])
  assert.equal(requests, 1)
  time += 91_000
  status = 304
  assert.equal(await latest(), '1.86')
  time += 91_000
  status = 503
  assert.equal(await latest(), null)
  time += 91_000
  status = 200
  tag = 'v1.87'
  assert.equal(await latest(), '1.87')
})
