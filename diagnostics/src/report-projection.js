const numeric = ['Seed','seed','Version','CollectedTotal','InitialAvailableValue','TotalAvailableValue','ProfitQuota','QuotaFulfilled','DaysUntilDeadline']
const coordinates = ['x','y','z','X','Y','Z']
const textFields = ['Name','Interior','Weather','Enemy','ItemType','CauseOfDeath']
const publicLabel = /^[\p{L}\p{N} _.,'()+-]{1,100}$/u
const positions = ['Position','SpawnPosition','DespawnPosition','EndPosition']

function project(value, fields) {
  const result = {}
  if (value == null || typeof value !== 'object' || Array.isArray(value)) return result
  for (const key of fields) {
    if (!Object.hasOwn(value, key)) continue
    const item = value[key]
    if (item === null || typeof item === 'boolean' || (typeof item === 'number' && Number.isFinite(item) && Math.abs(item) < 1e15)) result[key] = item
    else if (textFields.includes(key) && typeof item === 'string' &&
      (item === '' || (publicLabel.test(item) && !/\d{15,}|\b(?:\d{1,3}\.){3}\d{1,3}\b/.test(item)))) result[key] = item
    else if (['SpawnTime','TimeOfDeath'].includes(key) && typeof item === 'string' && /^(?:\d{1,2}:\d{2}(?::\d{2})?(?: [AP]M)?)?$/.test(item)) result[key] = item
    else if (positions.includes(key)) {
      if (Array.isArray(item) && item.length === 3 && item.every(n => Number.isFinite(n) && Math.abs(n) < 1e15)) result[key] = item
      else if (!Array.isArray(item)) result[key] = project(item, coordinates)
    }
  }
  return result
}

export const excludedReportSections = ['HazardInfo','BeeInfo','EggInfo','KnifeInfo','ShotgunInfo','EventInfo','ShopSales','FurnitureInfo','GiftBoxesOpened']

export function projectSessionReport(report) {
  const result = project(report, numeric)
  if (!report || typeof report !== 'object') return result
  for (const [key, fields] of [['MoonInfo', ['Name','Weather']], ['DungeonInfo', ['Interior','ItemCount']],
    ['PerformanceInfo', ['CollectedNoExtra','CollectedTotal','InitialAvailableValue','TotalAvailableValue','ExtraFromOldGift']],
    ['QuotaInfo', ['ValueSold','NewQuota']]]) {
    if (Object.hasOwn(report, key)) result[key] = project(report[key], fields)
  }
  if (report.Players && typeof report.Players === 'object') {
    result.Players = Object.fromEntries(Object.values(report.Players).map((player, index) => [
      'player-' + (index + 1), project(player, ['Alive','Disconnected','TimeOfDeath','CauseOfDeath'])
    ]))
  }
  for (const [key, fields] of [
    ...['SpawnedItems','MissedItems'].map(key => [key, ['ItemType','Value','SpawnPosition','DespawnPosition','ScrapInsideGiftValue','CollectedOnPreviousDay']]),
    ...['IndoorSpawns','DayTimeSpawns','NightTimeSpawns'].map(key => [key, ['Enemy','SpawnTime','TimeOfDeath','SpawnPosition','EndPosition']])
  ]) {
    if (Array.isArray(report[key])) result[key] = report[key].map(row => project(row, fields))
  }
  return result
}
