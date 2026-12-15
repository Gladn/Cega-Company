const TYPE = /^[A-Za-z][A-Za-z0-9.]{0,63}$/

export function readExtra(event, fail) {
  const schema = event.schemaVersion == null ? 1 : event.schemaVersion
  if (schema !== 1 && schema !== 2) fail(400, 'invalid_schema')
  const eventType = event.eventType == null ? null : String(event.eventType)
  if (eventType != null && !TYPE.test(eventType)) fail(400, 'invalid_event_type')
  if (event.seed != null && !Number.isInteger(event.seed)) fail(400, 'invalid_seed')
  const stack = event.stack == null ? null : String(event.stack).slice(0, 12288)
  const detail = event.detail == null ? null : plainObject(event.detail, 0, fail)
  return {
    schemaVersion: schema,
    eventType,
    stack,
    detail: detail == null ? null : JSON.stringify(detail).slice(0, 24576)
  }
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
    if (item != null && typeof item === 'object') copy[key] = Array.isArray(item) ? item.slice(0, 8).map(String) : plainObject(item, depth + 1, fail)
    else if (typeof item === 'string') copy[key] = item.replace(/[A-Za-z]:\\Users\\[^\\]+/gi, 'C:\\Users\\player').slice(0, 512)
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
