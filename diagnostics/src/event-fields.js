const TYPE = /^[A-Za-z][A-Za-z0-9.]{0,63}$/

export function readExtra(event, fail) {
  const schema = event.schemaVersion == null ? 1 : event.schemaVersion
  if (schema !== 1 && schema !== 2) fail(400, 'invalid_schema')
  const eventType = event.eventType == null ? null : String(event.eventType)
  if (eventType != null && !TYPE.test(eventType)) fail(400, 'invalid_event_type')
  if (event.seed != null && !Number.isInteger(event.seed)) fail(400, 'invalid_seed')
  const stack = event.stack == null ? null : fitUtf8(String(event.stack), 12 * 1024)
  const detail = event.detail == null ? null : boundDetail(event.detail, Math.max(512, 20 * 1024 - utf8(stack || '')), fail)
  return {
    schemaVersion: schema,
    eventType,
    stack,
    detail
  }
}

function utf8(value) {
  return Buffer.byteLength(value, 'utf8')
}

function fitUtf8(value, budget) {
  if (utf8(value) <= budget) return value
  let end = value.length
  while (end > 0 && utf8(value.slice(0, end)) > budget) end = Math.floor(end * 0.75)
  return value.slice(0, end)
}

export function boundDetail(value, budget, fail) {
  if (typeof value === 'string') return JSON.stringify({ capture: 'invalid_legacy_detail' })
  const copy = plainObject(value, 0, fail)
  const truncated = []
  let text = JSON.stringify(copy)
  let guard = 0
  while (utf8(text) > budget && guard < 24) {
    guard += 1
    if (!shrink(copy, truncated)) break
    text = JSON.stringify(copy)
  }
  if (utf8(text) > budget) text = JSON.stringify({ capture: 'partial', truncatedFields: ['detail'] })
  else if (truncated.length) {
    const parsed = JSON.parse(text)
    parsed.capture = 'partial'
    parsed.truncatedFields = truncated.slice(0, 8)
    text = JSON.stringify(parsed)
    if (utf8(text) > budget) text = JSON.stringify({ capture: 'partial', truncatedFields: ['detail'] })
  }
  return text
}

function shrink(value, truncated) {
  let found = false
  const walk = (node) => {
    if (!node || typeof node !== 'object') return
    for (const key of Object.keys(node)) {
      const item = node[key]
      if (typeof item === 'string' && item.length > 32) {
        node[key] = item.slice(0, Math.floor(item.length / 2))
        if (!truncated.includes(key)) truncated.push(key)
        found = true
      } else if (item && typeof item === 'object') walk(item)
    }
  }
  walk(value)
  return found
}

function plainObject(value, depth, fail) {
  if (value == null || typeof value !== 'object' || Array.isArray(value)) fail(400, 'invalid_detail')
  if (depth > 4) fail(400, 'detail_too_deep')
  const copy = {}
  const keys = Object.keys(value).slice(0, 32)
  for (const key of keys) {
    if (key === '__proto__' || key === 'constructor' || key === 'prototype') continue
    const item = value[key]
    if (typeof item === 'number' && !Number.isFinite(item)) fail(400, 'invalid_number')
    if (item != null && typeof item === 'object') {
      if (Array.isArray(item)) {
        copy[key] = item.slice(0, 8).map((entry) => entry != null && typeof entry === 'object' ? { capture: 'partial' } : entry)
      } else copy[key] = plainObject(item, depth + 1, fail)
    } else if (typeof item === 'string') copy[key] = item.replace(/[A-Za-z]:\\Users\\[^\\]+/gi, 'C:\\Users\\player').replace(/\b7656\d{13}\b/g, '[redacted id]')
    else copy[key] = item
  }
  return copy
}

export function fingerprintV2(event) {
  const message = String(event.message || '').split('\n')[0]
  const stack = String(event.stack || event.message || '')
  const frames = stack.split('\n').map((line) => line.trim()).filter((line) => line.startsWith('at ') || line.includes('wrapper dynamic-method') || line.includes('DMD<')).slice(0, 4)
  return [event.eventType || '', message, frames.join('\n')].join('\n')
}
