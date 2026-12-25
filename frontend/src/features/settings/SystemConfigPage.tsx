import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import type { ChangeEvent, FormEvent, RefObject } from 'react'
import { settingsApi } from './api'
import type { CreateSettingInput, SettingUpdate, SystemSetting } from './types'
import { Field, firstError } from '@/shared/components/Field'
import { FilterBar, TextFilter } from '@/shared/components/FilterBar'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Modal } from '@/shared/components/Modal'
import { Presence } from '@/shared/components/Presence'
import { Shape, TableShapes } from '@/shared/components/Shapes'
import { SortableHeader } from '@/shared/components/SortableHeader'
import { SortSelect } from '@/shared/components/SortSelect'
import { splitErrors } from '@/shared/lib/formErrors'
import { formatLocalDateTime } from '@/shared/lib/format'
import { matches } from '@/shared/lib/matches'
import { notify } from '@/shared/lib/notify'
import { sortRows, type Sort, type SortColumn } from '@/shared/lib/sorting'

const MAX_TEXT = 500
const MAX_NAME = 100
const NAME_PATTERN = /^[a-z][a-z0-9_]*$/
const NAME_PATTERN_MESSAGE = 'Use lowercase letters, digits and underscores, starting with a letter (e.g. audit_page_size).'
const SETTINGS_KEY = ['admin', 'settings']

type SortKey = 'name' | 'value' | 'remarks' | 'modified'

const columns: SortColumn<SortKey>[] = [
  { key: 'name', label: 'Name', className: 'settings-col--name' },
  { key: 'value', label: 'Value', className: 'settings-col--value' },
  { key: 'remarks', label: 'Remarks', className: 'settings-col--remarks' },
  { key: 'modified', label: 'Modified On', className: 'settings-col--modified' },
]
/** The saved text, like the filters, so a row does not move while it is being edited. */
const sortValues: Record<SortKey, (setting: SystemSetting, index: number) => string | number | null> = {
  name: (_, index) => index, // the rows are kept in the server's name order
  value: (setting) => setting.value,
  remarks: (setting) => setting.remarks,
  modified: (setting) => Date.parse(setting.modifiedOn),
}

interface Draft {
  value: string
  remarks: string
}

const noFilters = { name: '', value: '', remarks: '' }

type RowErrors = Partial<Record<'value' | 'remarks', string>>

const plural = (count: number) => `${count} ${count === 1 ? 'setting' : 'settings'}`

/** Same order as the server (ordinal, upper-cased name) so an added row lands where a reload would put it. */
const byName = (a: SystemSetting, b: SystemSetting) => {
  const x = a.name.toUpperCase()
  const y = b.name.toUpperCase()
  return x < y ? -1 : x > y ? 1 : 0
}

/** What the server would store for a draft: trimmed value, blank remarks as null. */
const normalize = (draft: Draft) => ({ value: draft.value.trim(), remarks: draft.remarks.trim() || null })

const isChanged = (setting: SystemSetting, draft: Draft | undefined) => {
  if (!draft) return false
  const next = normalize(draft)
  return next.value !== setting.value || next.remarks !== setting.remarks
}

export function SystemConfigPage() {
  const queryClient = useQueryClient()
  const addButton = useRef<HTMLButtonElement>(null)
  const [drafts, setDrafts] = useState<Record<string, Draft>>({})
  const [rowErrors, setRowErrors] = useState<Record<string, RowErrors>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [adding, setAdding] = useState(false)
  const [sort, setSort] = useState<Sort<SortKey>>({ by: 'name', dir: 'asc' })
  const [filters, setFilters] = useState(noFilters)

  const settings = useQuery({ queryKey: SETTINGS_KEY, queryFn: settingsApi.settings })
  const rows = settings.data ?? []
  const changed = rows.filter((row) => isChanged(row, drafts[row.id]))
  // The filters look at the saved text, and a row being edited always stays: typing cannot make it vanish, and Save never
  // sends (or reports an error on) a row that is out of sight.
  const shown = sortRows(rows, sort, sortValues).filter(
    (row) =>
      drafts[row.id] !== undefined ||
      (matches(row.name, filters.name) && matches(row.value, filters.value) && matches(row.remarks, filters.remarks)),
  )
  const filterBox = (field: keyof typeof filters, label: string) => (
    <TextFilter
      id={`settings-filter-${field}`}
      label={label}
      value={filters[field]}
      onChange={(text) => setFilters((current) => ({ ...current, [field]: text }))}
    />
  )

  const save = useMutation({
    mutationFn: (items: SettingUpdate[]) => settingsApi.updateSettings(items),
    onSuccess: (updated, items) => {
      queryClient.setQueryData(SETTINGS_KEY, updated)
      // The number per day and the months ahead show on the calendar.
      void queryClient.invalidateQueries({ queryKey: ['calendar'] })
      setDrafts({})
      setRowErrors({})
      setFormError(null)
      notify.success(`Saved ${plural(items.length)}.`)
    },
    onError: (error, items) => {
      // The server reports row errors by position in the request, which is the list of changed rows we sent.
      const keys = items.flatMap((_, index) => [`items[${index}].value`, `items[${index}].remarks`])
      const { fieldErrors, formMessage } = splitErrors(error, keys, 'Could not save the settings. Please try again.')
      const next: Record<string, RowErrors> = {}
      items.forEach((item, index) => {
        const value = firstError(fieldErrors, `items[${index}].value`)
        const remarks = firstError(fieldErrors, `items[${index}].remarks`)
        if (value || remarks) next[item.id] = { value, remarks }
      })
      setRowErrors(next)
      setFormError(formMessage)
    },
  })

  function edit(setting: SystemSetting, field: keyof Draft, text: string) {
    setDrafts((current) => {
      const draft = current[setting.id] ?? { value: setting.value, remarks: setting.remarks ?? '' }
      return { ...current, [setting.id]: { ...draft, [field]: text } }
    })
    setRowErrors((current) => {
      const rest = { ...current }
      delete rest[setting.id]
      return rest
    })
    setFormError(null)
  }

  /** A row put back to its saved text is no longer being edited: once focus leaves it, the filters apply to it again. */
  function leaveRow(setting: SystemSetting) {
    if (!drafts[setting.id] || isChanged(setting, drafts[setting.id])) return
    setDrafts((current) => {
      const rest = { ...current }
      delete rest[setting.id]
      return rest
    })
  }

  function discard() {
    setDrafts({})
    setRowErrors({})
    setFormError(null)
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (save.isPending || changed.length === 0) return

    // The same checks the server makes, so an obvious mistake does not cost a round trip.
    const problems: Record<string, RowErrors> = {}
    const items: SettingUpdate[] = changed.map((row) => {
      const next = normalize(drafts[row.id])
      const errors: RowErrors = {}
      if (next.value.length === 0) errors.value = 'Value is required.'
      else if (next.value.length > MAX_TEXT) errors.value = `Value must be ${MAX_TEXT} characters or fewer.`
      if ((next.remarks?.length ?? 0) > MAX_TEXT) errors.remarks = `Remarks must be ${MAX_TEXT} characters or fewer.`
      if (errors.value || errors.remarks) problems[row.id] = errors
      return { id: row.id, ...next }
    })
    setFormError(null)
    if (Object.keys(problems).length > 0) {
      setRowErrors(problems)
      return
    }
    setRowErrors({})
    save.mutate(items)
  }

  const dirty = changed.length > 0
  const saving = save.isPending

  return (
    <div className="stack">
      <div className="row row--between">
        <h1>System Config</h1>
        {settings.data && (
          <button ref={addButton} type="button" className="btn btn-primary" onClick={() => setAdding(true)}>
            Add setting
          </button>
        )}
      </div>
      <p className="muted">Changes to built-in settings apply immediately. Added settings are stored for future use.</p>

      <FilterBar label="Filter settings">
        {filterBox('name', 'Name')}
        {filterBox('value', 'Value')}
        {filterBox('remarks', 'Remarks')}
        <SortSelect id="settings-sort" columns={columns} sort={sort} onSort={setSort} phoneOnly />
      </FilterBar>

      <FirstLoad pending={settings.isPending} label="Loading settings…" shapes={<SettingsShapes />}>
        {settings.isError && (
          <div role="alert" className="alert alert--error">
            Could not load settings. Please try again.
          </div>
        )}

        {settings.data && (
          <form className="stack" onSubmit={onSubmit} noValidate>
            <div className="row row--actions">
              <button type="button" className="btn" onClick={discard} disabled={!dirty || saving}>
                Discard
              </button>
              <button type="submit" className="btn btn-primary" disabled={!dirty || saving}>
                Save
              </button>
            </div>

            {formError && (
              <div role="alert" className="alert alert--error">
                {formError}
              </div>
            )}

            <table className="settings-table" role="table" aria-label="System settings">
              <thead role="rowgroup">
                <tr role="row">
                  {columns.map((column) => (
                    <SortableHeader key={column.key} column={column} sort={sort} onSort={setSort} />
                  ))}
                </tr>
              </thead>
              <tbody role="rowgroup">
                {shown.map((setting) => {
                  const draft = drafts[setting.id]
                  const modified = isChanged(setting, draft)
                  const errors = rowErrors[setting.id] ?? {}
                  const valueId = `setting-${setting.id}-value`
                  const remarksId = `setting-${setting.id}-remarks`
                  return (
                    <tr
                      key={setting.id}
                      role="row"
                      className={modified ? 'settings-row settings-row--modified' : 'settings-row'}
                      onBlur={(event) => {
                        if (!event.currentTarget.contains(event.relatedTarget)) leaveRow(setting)
                      }}
                    >
                      <th role="rowheader" scope="row" data-label="Name" className="settings-cell settings-cell--name">
                        <span className="settings-name">{setting.name}</span>
                        {modified && <span className="settings-badge">Modified</span>}
                      </th>
                      <td role="cell" data-label="Value" className="settings-cell">
                        <input
                          id={valueId}
                          aria-label={`Value for ${setting.name}`}
                          autoComplete="off"
                          spellCheck={false}
                          readOnly={saving}
                          value={draft?.value ?? setting.value}
                          onChange={(event) => edit(setting, 'value', event.target.value)}
                          {...(errors.value ? { 'aria-invalid': true, 'aria-describedby': `${valueId}-error` } : {})}
                        />
                        {errors.value && (
                          <span id={`${valueId}-error`} className="field-error">
                            {errors.value}
                          </span>
                        )}
                      </td>
                      <td role="cell" data-label="Remarks" className="settings-cell">
                        <input
                          id={remarksId}
                          aria-label={`Remarks for ${setting.name}`}
                          autoComplete="off"
                          readOnly={saving}
                          value={draft?.remarks ?? setting.remarks ?? ''}
                          onChange={(event) => edit(setting, 'remarks', event.target.value)}
                          {...(errors.remarks ? { 'aria-invalid': true, 'aria-describedby': `${remarksId}-error` } : {})}
                        />
                        {errors.remarks && (
                          <span id={`${remarksId}-error`} className="field-error">
                            {errors.remarks}
                          </span>
                        )}
                      </td>
                      <td role="cell" data-label="Modified On" className="settings-cell settings-cell--modified">
                        <time dateTime={setting.modifiedOn}>{formatLocalDateTime(setting.modifiedOn)}</time>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
            {shown.length === 0 && <p>No settings match.</p>}
          </form>
        )}
      </FirstLoad>

      <Presence>
        {adding && (
          <AddSettingDialog
            returnFocusTo={addButton}
            onClose={() => setAdding(false)}
            onAdded={(created) => {
              queryClient.setQueryData<SystemSetting[]>(SETTINGS_KEY, (current) => [...(current ?? []), created].sort(byName))
              // The new row must be in view, whatever was filtered.
              setFilters(noFilters)
              notify.success('Setting added.')
              setFormError(null)
              setAdding(false)
            }}
          />
        )}
      </Presence>
    </div>
  )
}

/** The settings while they load: the two buttons, then a row of inputs per setting. */
function SettingsShapes() {
  return (
    <>
      <div className="row row--actions">
        <Shape kind="control" width="5.5rem" />
        <Shape kind="control" width="4.25rem" />
      </div>
      <TableShapes
        className="settings-table"
        columns={columns.map(({ key, label, className }) => ({ label, className, kind: key === 'value' || key === 'remarks' ? 'control' : 'text' }))}
      />
    </>
  )
}

const emptyForm = { name: '', value: '', remarks: '' }
const dialogFieldKeys = ['name', 'value', 'remarks']

interface AddSettingDialogProps {
  returnFocusTo: RefObject<HTMLButtonElement | null>
  onClose: () => void
  onAdded: (created: SystemSetting) => void
}

function AddSettingDialog({ returnFocusTo, onClose, onAdded }: AddSettingDialogProps) {
  const [form, setForm] = useState(emptyForm)
  const [errors, setErrors] = useState<Record<string, string[]>>({})
  const [formError, setFormError] = useState<string | null>(null)

  const create = useMutation({
    mutationFn: (input: CreateSettingInput) => settingsApi.createSetting(input),
    onSuccess: onAdded,
    onError: (error) => {
      const { fieldErrors, formMessage } = splitErrors(error, dialogFieldKeys, 'Could not add the setting.')
      setErrors(fieldErrors)
      setFormError(formMessage)
    },
  })

  const set = (field: keyof typeof emptyForm) => (event: ChangeEvent<HTMLInputElement>) =>
    setForm((current) => ({ ...current, [field]: event.target.value }))

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (create.isPending) return

    const name = form.name.trim()
    const value = form.value.trim()
    const remarks = form.remarks.trim()
    const problems: Record<string, string[]> = {}
    if (name.length === 0) problems.name = ['Name is required.']
    else if (name.length > MAX_NAME) problems.name = [`Name must be ${MAX_NAME} characters or fewer.`]
    else if (!NAME_PATTERN.test(name.toLowerCase())) problems.name = [NAME_PATTERN_MESSAGE]
    if (value.length === 0) problems.value = ['Value is required.']
    else if (value.length > MAX_TEXT) problems.value = [`Value must be ${MAX_TEXT} characters or fewer.`]
    if (remarks.length > MAX_TEXT) problems.remarks = [`Remarks must be ${MAX_TEXT} characters or fewer.`]

    setFormError(null)
    setErrors(problems)
    if (Object.keys(problems).length > 0) return
    create.mutate({ name, value, remarks: remarks || null })
  }

  return (
    <Modal labelledBy="add-setting-heading" returnFocusTo={returnFocusTo} onClose={() => !create.isPending && onClose()}>
      <form className="stack" onSubmit={onSubmit} noValidate>
        <h2 id="add-setting-heading">Add setting</h2>
        {formError && (
          <div role="alert" className="alert alert--error">
            {formError}
          </div>
        )}
        <Field id="newSettingName" label="Name" hint="Lowercase letters, digits and underscores, e.g. audit_page_size." error={firstError(errors, 'name')}>
          <input id="newSettingName" autoComplete="off" autoCapitalize="none" spellCheck={false} value={form.name} onChange={set('name')} />
        </Field>
        <Field id="newSettingValue" label="Value" error={firstError(errors, 'value')}>
          <input id="newSettingValue" autoComplete="off" spellCheck={false} value={form.value} onChange={set('value')} />
        </Field>
        <Field id="newSettingRemarks" label="Remarks" hint="Optional." error={firstError(errors, 'remarks')}>
          <input id="newSettingRemarks" autoComplete="off" value={form.remarks} onChange={set('remarks')} />
        </Field>
        <div className="row row--end">
          <button type="button" className="btn" onClick={onClose} disabled={create.isPending}>
            Cancel
          </button>
          <button type="submit" className="btn btn-primary" disabled={create.isPending}>
            Add
          </button>
        </div>
      </form>
    </Modal>
  )
}
