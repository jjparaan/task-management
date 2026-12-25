export interface SystemSetting {
  id: string
  name: string
  value: string
  remarks: string | null
  modifiedOn: string
}
export interface CreateSettingInput {
  name: string
  value: string
  remarks: string | null
}
/** One changed row in the bulk save; the name is fixed so it is never sent. */
export interface SettingUpdate {
  id: string
  value: string
  remarks: string | null
}
