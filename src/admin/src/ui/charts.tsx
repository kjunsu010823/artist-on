// ECharts in the console's look. Series colors follow a fixed, color-blind checked order and belong to one meaning each.
import { BarChart, HeatmapChart, LineChart, SankeyChart, ScatterChart, TreemapChart } from 'echarts/charts'
import { GridComponent, MarkAreaComponent, MarkLineComponent, TooltipComponent, VisualMapComponent } from 'echarts/components'
import * as echarts from 'echarts/core'
import { LabelLayout } from 'echarts/features'
import { CanvasRenderer } from 'echarts/renderers'
import type { EChartsCoreOption, EChartsType } from 'echarts/core'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { clock, day, dec, hhmm, num, short } from '../lib/format'
import { Module } from './kit'

echarts.use([
  LineChart, BarChart, HeatmapChart, ScatterChart, SankeyChart, TreemapChart,
  GridComponent, TooltipComponent, MarkLineComponent, MarkAreaComponent, VisualMapComponent, LabelLayout, CanvasRenderer,
])

/** Validated on the module surface (#1b2429): lightness band, chroma, color-blind separation, contrast. */
export const SERIES = ['#338ced', '#e76624', '#00a888', '#d28e05', '#e24d8b', '#0aac23', '#9887ef']
export const OTHER = '#6d7b82'
export const RAMP = ['#1d2f42', '#1757ac', '#2a78d6', '#5598e7', '#86b6ef', '#b7d3f6']
const INK = '#efe9dc'
const INK_2 = '#b4bdbd'
const INK_3 = '#8a979c'
const LINE = '#2d3a42'
const SURFACE = '#1b2429'
export const WARN = '#fbb315'
export const CRIT = '#dc3c3d'
const FONT = "'Pretendard Variable', Pretendard, sans-serif"

/** A phone has no room for names inside a chart; the tooltip and the table still have them. */
const narrow = () => window.matchMedia('(max-width: 700px)').matches

export type Pick = { name: string; seriesName?: string; dataIndex: number }

/** When only the numbers changed, the chart moves to them instead of being drawn again from nothing. */
const shape = (option: EChartsCoreOption) =>
  ((option.series ?? []) as { type?: string; name?: string; markLine?: { data: unknown[] }; markArea?: { data: unknown[] } }[])
    .map((s) => [s.type, s.name, s.markLine?.data.length, s.markArea?.data.length].join(':'))
    .join('|')

export function Chart({
  option,
  height = 220,
  label,
  group,
  onPick,
}: {
  option: EChartsCoreOption
  height?: number
  label: string
  /** charts with the same group share one crosshair */
  group?: string
  onPick?: (p: Pick) => void
}) {
  const box = useRef<HTMLDivElement>(null)
  const chart = useRef<EChartsType | null>(null)
  const drawn = useRef('')
  const pick = useRef(onPick)
  pick.current = onPick
  useEffect(() => {
    const made = echarts.init(box.current!, null, { renderer: 'canvas' })
    chart.current = made
    drawn.current = ''
    if (group) {
      made.group = group
      echarts.connect(group)
    }
    made.on('click', (p) => pick.current?.({ name: p.name, seriesName: p.seriesName, dataIndex: p.dataIndex }))
    const resize = new ResizeObserver(() => made.resize())
    resize.observe(box.current!)
    return () => {
      resize.disconnect()
      made.dispose()
      chart.current = null
    }
  }, [group])
  useEffect(() => {
    const next = shape(option)
    chart.current?.setOption(
      { textStyle: { fontFamily: FONT, color: INK_2 }, animationDuration: 300, animationDurationUpdate: 300, ...option },
      { notMerge: next !== drawn.current },
    )
    drawn.current = next
  }, [option, group])
  return <div ref={box} className={'chart' + (onPick ? ' pick' : '')} style={{ height }} role="img" aria-label={label} />
}

const axisText = { color: INK_3, fontSize: 11, fontFamily: FONT }
export const grid = { left: 8, right: 12, top: 14, bottom: 4, outerBoundsMode: 'same' as const, outerBoundsContain: 'axisLabel' as const }
export const tooltip = {
  backgroundColor: '#0d1215',
  borderColor: '#465661',
  borderWidth: 1,
  padding: [8, 12],
  textStyle: { color: INK, fontSize: 12, fontFamily: FONT },
  confine: true,
}
export const valueAxis = (format: (v: number) => string = short, extra: object = {}) => ({
  type: 'value' as const,
  axisLabel: { ...axisText, formatter: format },
  splitLine: { lineStyle: { color: LINE } },
  splitNumber: 4,
  ...extra,
})
export const categoryAxis = (data: string[], extra: object = {}) => ({
  type: 'category' as const,
  data,
  axisLabel: { ...axisText, hideOverlap: true },
  axisLine: { lineStyle: { color: '#465661' } },
  axisTick: { show: false },
  ...extra,
})

export interface Zone {
  from: number
  to: number
  text: string
}

/** Where incidents fall on a time axis. One that started before the first point is cut there. */
export function zonesOf(times: string[], incidents: { title: string; openedAt: string; resolvedAt?: string }[] = []): Zone[] {
  if (times.length < 2) return []
  const at = times.map((t) => new Date(t).getTime())
  return incidents.flatMap((i) => {
    const open = new Date(i.openedAt).getTime()
    const close = i.resolvedAt ? new Date(i.resolvedAt).getTime() : Date.now()
    if (close < at[0]! || open > at[at.length - 1]!) return []
    const from = Math.max(0, at.findIndex((t) => t >= open) - 1)
    const to = at.findIndex((t) => t >= close)
    return [{ from, to: to < 0 ? at.length - 1 : Math.max(to, from + 1), text: i.title }]
  })
}

export interface Line {
  name: string
  color: string
  values: (number | null)[]
  area?: boolean
  dashed?: boolean
}

const escape = (s: string) => s.replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]!)
export const tip = (title: string, rows: [string, string, string?][]) =>
  `<div style="color:${INK_3};margin-bottom:4px">${escape(title)}</div>` +
  rows
    .map(
      ([name, value, color]) =>
        `<div style="display:flex;gap:14px;align-items:center;justify-content:space-between"><span>${
          color ? `<i style="display:inline-block;width:10px;height:3px;border-radius:2px;background:${color};margin-right:7px;vertical-align:middle"></i>` : ''
        }${escape(name)}</span><b style="font-family:'JetBrains Mono Variable',monospace;font-weight:600">${escape(value)}</b></div>`,
    )
    .join('')

/** Lines over time, one shared scale, one crosshair for all series. */
export function timeLines(
  times: string[],
  lines: Line[],
  { format = short, exact = dec, stamp = 'time', marks = [], zones = [], stacked, ticks, step, max, log }: {
    format?: (v: number) => string
    exact?: (v: number) => string
    stamp?: 'time' | 'day' | 'plain'
    marks?: { at: number; text: string }[]
    /** shaded stretches, for example while an incident was open */
    zones?: Zone[]
    stacked?: boolean
    /** axis text when the tooltip title is longer than what fits on the axis */
    ticks?: string[]
    /** the value holds until the next point */
    step?: boolean
    max?: number
    /** every grid line is ten times the one below, so one very slow minute does not flatten the rest */
    log?: boolean
  } = {},
): EChartsCoreOption {
  const long = stamp === 'time' && times.length > 1 && new Date(times[times.length - 1]!).getTime() - new Date(times[0]!).getTime() > 36 * 3_600_000
  const title = (i: number) => (stamp === 'time' ? day(times[i]!) + ' ' + hhmm(times[i]!) : stamp === 'day' ? day(times[i]!) : times[i]!)
  return {
    grid: { ...grid, top: marks.length ? 24 : 14 },
    tooltip: {
      ...tooltip,
      trigger: 'axis',
      axisPointer: { type: 'line', lineStyle: { color: INK_3, width: 1 } },
      formatter: (p: { dataIndex: number }[]) => {
        const i = p[0]!.dataIndex
        const rows: [string, string, string?][] = lines.map((l) => [l.name, l.values[i] === null || l.values[i] === undefined ? '—' : exact(l.values[i]!), l.color])
        const during = [...new Set(zones.filter((z) => z.from <= i && i <= z.to).map((z) => z.text))]
        return tip(title(i), [...rows, ...during.map((t): [string, string, string] => ['인시던트', t, CRIT])])
      },
    },
    xAxis: categoryAxis(ticks ?? times.map((t) => (stamp === 'time' ? (long ? day(t) : hhmm(t)) : stamp === 'day' ? day(t) : t)), {
      boundaryGap: false,
      // Over several days a date belongs where its day starts, once.
      ...(long && { axisLabel: { ...axisText, hideOverlap: true, interval: (i: number) => i > 0 && day(times[i]!) !== day(times[i - 1]!) } }),
    }),
    yAxis: valueAxis(format, log ? { type: 'log', min: 1, axisLine: { show: false } } : { max }),
    series: lines.map((l, i) => ({
      name: l.name,
      type: 'line',
      stack: stacked ? 'all' : undefined,
      data: log ? l.values.map((v) => (v === null ? null : Math.max(1, v))) : l.values,
      symbol: 'circle',
      symbolSize: 7,
      showSymbol: times.length === 1,
      connectNulls: false,
      step: step ? 'end' : undefined,
      lineStyle: { width: 2, color: l.color, type: l.dashed ? 'dashed' : 'solid' },
      itemStyle: { color: l.color, borderColor: SURFACE, borderWidth: 2 },
      areaStyle: l.area && !log ? { color: l.color, opacity: stacked ? 0.35 : 0.12 } : undefined,
      emphasis: { disabled: true },
      markLine:
        i === 0 && marks.length
          ? {
              symbol: 'none',
              silent: true,
              lineStyle: { color: INK_2, type: 'solid', width: 1 },
              label: { color: INK_2, fontSize: 11, formatter: '{b}', position: 'end', rotate: 0 },
              data: marks.map((m) => ({ xAxis: m.at, name: m.text })),
            }
          : undefined,
      markArea:
        i === 0 && zones.length
          ? { silent: true, itemStyle: { color: CRIT, opacity: 0.12 }, data: zones.map((z) => [{ xAxis: z.from }, { xAxis: z.to }]) }
          : undefined,
    })),
  }
}

const below = (s: { values: number[] }) => s.values.some((v) => v < 0)

/** Upright bars. With two or more series they are stacked, separated by a thin gap. */
export function bars(
  names: string[],
  series: { name: string; color: string; values: number[] }[],
  { exact = num, format = short, side, labels, marks = [], dense }: {
    exact?: (v: number) => string
    format?: (v: number) => string
    side?: boolean
    labels?: boolean
    /** lines across a name; "at" may fall between two names */
    marks?: { at: number; text: string }[]
    /** many narrow bars, such as one per minute */
    dense?: boolean
  } = {},
): EChartsCoreOption {
  return {
    grid: { ...grid, top: labels || marks.length ? 22 : 14 },
    tooltip: {
      ...tooltip,
      trigger: 'axis',
      axisPointer: { type: 'shadow', shadowStyle: { color: 'rgba(239,233,220,0.06)' } },
      formatter: (p: { dataIndex: number }[]) => {
        const i = p[0]!.dataIndex
        return tip(names[i]!, series.map((s) => [s.name, exact(s.values[i]!), series.length > 1 ? s.color : undefined]))
      },
    },
    xAxis: categoryAxis(names),
    yAxis: valueAxis(format),
    series: series.map((s, i) => ({
      name: s.name,
      type: 'bar',
      stack: side ? undefined : 'all',
      data: s.values,
      barMaxWidth: 26,
      barGap: '8%',
      barCategoryGap: dense ? '18%' : undefined,
      itemStyle: {
        color: s.color,
        borderColor: SURFACE,
        borderWidth: series.length > 1 && !side && !dense ? 1 : 0,
        // Only the end of a stack is round: the last series above zero, and the one below it.
        borderRadius: dense ? 0 : below(s) ? [0, 0, 4, 4] : side || i === series.length - 1 || below(series[i + 1]!) ? [4, 4, 0, 0] : 0,
      },
      label: labels ? { show: true, position: 'top', color: INK_2, fontSize: 11, formatter: (p: { value: number }) => (p.value ? format(p.value) : '') } : undefined,
      emphasis: { disabled: true },
      markLine:
        i === 0 && marks.length
          ? {
              symbol: 'none',
              silent: true,
              lineStyle: { color: INK_2, type: 'dashed', width: 1 },
              label: { color: INK_2, fontSize: 11, formatter: '{b}', position: 'end' },
              data: marks.map((m) => ({ xAxis: m.at, name: m.text })),
            }
          : undefined,
    })),
  }
}

/** Bars that lie down, for names that need reading. One value each, so one color. */
export function ranking(names: string[], values: number[], { exact = num, color = SERIES[0]! }: { exact?: (v: number) => string; color?: string | ((i: number) => string) } = {}): EChartsCoreOption {
  return {
    grid: { ...grid, right: 64 },
    tooltip: {
      ...tooltip,
      trigger: 'item',
      formatter: (p: { dataIndex: number }) => tip(names[p.dataIndex]!, [['값', exact(values[p.dataIndex]!)]]),
    },
    xAxis: valueAxis(short, { axisLabel: { show: false }, splitLine: { show: false } }),
    yAxis: categoryAxis(names, { inverse: true, axisLabel: { color: INK_2, fontSize: 12 }, axisLine: { show: false } }),
    series: [
      {
        type: 'bar',
        data: values.map((v, i) => ({ value: v, itemStyle: { color: typeof color === 'function' ? color(i) : color, borderRadius: [0, 4, 4, 0] } })),
        barMaxWidth: 16,
        label: { show: true, position: 'right', color: INK_2, fontSize: 11, formatter: (p: { value: number }) => exact(p.value) },
        emphasis: { disabled: true },
      },
    ],
  }
}

/** A value per cell, one hue from dark (few) to light (many). */
export function heat(columns: string[], rows: string[], cells: [number, number, number][], exact: (v: number, x: number, y: number) => string, { labels, max, curve, top: above }: {
    labels?: boolean
    /** column names over the cells, turned, for names that are too long to stand side by side */
    top?: boolean
    max?: number
    /** spread small values over more of the colors, for counts where a few cells tower over the rest */
    curve?: boolean
  } = {}): EChartsCoreOption {
  const top = max ?? Math.max(1, ...cells.map((c) => c[2]))
  const dense = columns.length > 30
  return {
    grid: { ...grid, top: 6 },
    tooltip: {
      ...tooltip,
      formatter: (p: { value: [number, number, number] }) => tip(`${rows[p.value[1]]} · ${columns[p.value[0]]}`, [['값', exact(p.value[2], p.value[0], p.value[1])]]),
    },
    xAxis: categoryAxis(columns, { axisLine: { show: false }, ...(above && { position: 'top', axisLabel: { color: INK_3, fontSize: 11, interval: 0, rotate: narrow() ? 60 : 38 } }) }),
    yAxis: categoryAxis(rows, { inverse: true, axisLine: { show: false }, axisLabel: { ...axisText, hideOverlap: true, interval: rows.length <= 14 ? 0 : 'auto' } }),
    visualMap: { show: false, min: 0, max: curve ? Math.sqrt(top) : top, dimension: curve ? 3 : 2, inRange: { color: RAMP } },
    series: [
      {
        type: 'heatmap',
        // Light cells need dark numbers.
        data: cells.map((c) => ({ value: curve ? [...c, Math.sqrt(c[2])] : c, label: { color: c[2] / top > 0.55 ? '#12181c' : INK } })),
        itemStyle: { borderColor: SURFACE, borderWidth: dense ? 1 : 2, borderRadius: dense ? 1 : 3 },
        label: labels && !(narrow() && columns.length > 8)
          ? { show: true, fontSize: 11, formatter: (p: { value: [number, number, number] }) => exact(...([p.value[2], p.value[0], p.value[1]] as const)) }
          : undefined,
        emphasis: { itemStyle: { borderColor: INK } },
      },
    ],
  }
}

export interface Dot {
  name: string
  x: number
  y: number
  size?: number
  rows: [string, string][]
}

/** Two measures of each thing on logarithmic axes, so the busy and the slow stand apart. The third measure is the size. */
export function scatter(
  series: { name: string; color: string; dots: Dot[] }[],
  x: { name: string; format: (v: number) => string; time?: boolean },
  y: { name: string; format: (v: number) => string },
  { labels = 0, limit }: { labels?: number; limit?: { y: number; text: string } } = {},
): EChartsCoreOption {
  const all = series.flatMap((s) => s.dots)
  const times = x.time ? all.map((d) => d.x) : []
  const stamp = Math.max(...times) - Math.min(...times) < 600_000 ? clock : hhmm
  const named = new Set([...all].sort((a, b) => b.x * b.y - a.x * a.y).slice(0, narrow() ? 0 : labels))
  const logAxis = (data: number[]) => ({
    type: 'log' as const,
    min: 10 ** Math.floor(Math.log10(Math.max(1e-3, Math.min(...data, 1e9)))),
    minorSplitLine: { show: false },
    axisLine: { show: false },
  })
  return {
    grid: { ...grid, top: 30, right: 48, bottom: 24 },
    tooltip: { ...tooltip, formatter: (p: { data: { dot: Dot } }) => tip(p.data.dot.name, p.data.dot.rows) },
    xAxis: {
      ...valueAxis(x.format, x.time ? { type: 'time' } : logAxis(all.map((d) => d.x))),
      name: x.name,
      nameLocation: 'middle',
      nameGap: 26,
      nameTextStyle: axisText,
      splitLine: { show: !x.time, lineStyle: { color: LINE } },
      ...(x.time && { axisLabel: { ...axisText, formatter: (v: number) => stamp(v), hideOverlap: true } }),
    },
    yAxis: { ...valueAxis(y.format, logAxis(all.map((d) => d.y))), name: y.name, nameTextStyle: { ...axisText, align: 'left' } },
    series: series.map((s, i) => ({
      name: s.name,
      type: 'scatter',
      data: s.dots.map((dot) => ({
        name: dot.name,
        value: [dot.x, dot.y],
        dot,
        symbolSize: dot.size ?? 9,
        label: named.has(dot) ? { show: true, position: 'top', formatter: dot.name, color: INK_2, fontSize: 11 } : undefined,
      })),
      labelLayout: { hideOverlap: true },
      itemStyle: { color: s.color, opacity: 0.78, borderColor: SURFACE, borderWidth: 1.5 },
      emphasis: { itemStyle: { opacity: 1, borderColor: INK } },
      markLine:
        i === 0 && limit
          ? { symbol: 'none', silent: true, lineStyle: { color: WARN, type: 'dashed', width: 1 }, label: { color: INK_2, fontSize: 11, formatter: limit.text, position: 'insideEndTop' }, data: [{ yAxis: limit.y }] }
          : undefined,
    })),
  }
}

export interface Stream {
  from: string
  to: string
  value: number
}

/** Where something comes from and where it goes, with the width as the amount. */
export function flow(
  nodes: { name: string; color: string; /** shown instead of the name, which must be unique */ label?: string; /** column, counted from the left */ depth?: number }[],
  streams: Stream[],
  exact: (v: number) => string = num,
  { measure = '금액', right = 150 }: { measure?: string; right?: number } = {},
): EChartsCoreOption {
  const labels = new Map(nodes.map((n) => [n.name, n.label ?? n.name]))
  const called = (name: string) => labels.get(name) ?? name
  const through = (name: string) => Math.max(sum(streams.filter((s) => s.from === name)), sum(streams.filter((s) => s.to === name)))
  const small = narrow()
  return {
    tooltip: {
      ...tooltip,
      formatter: (p: { dataType: string; name: string; data: { source?: string; target?: string; value: number } }) =>
        p.dataType === 'edge' ? tip(`${called(p.data.source!)} → ${called(p.data.target!)}`, [[measure, exact(p.data.value)]]) : tip(called(p.name), [[measure, exact(through(p.name))]]),
    },
    series: [
      {
        type: 'sankey',
        left: 12,
        right: small ? 84 : right,
        top: 10,
        bottom: 10,
        nodeWidth: 14,
        nodeGap: 12,
        draggable: false,
        data: nodes.map((n) => ({ name: n.name, depth: n.depth, itemStyle: { color: n.color, borderWidth: 0, borderRadius: 2 } })),
        links: streams.map((s) => ({ source: s.from, target: s.to, value: s.value })),
        lineStyle: { color: 'gradient', opacity: 0.32, curveness: 0.5 },
        label: { color: INK, fontSize: 12, fontFamily: FONT, formatter: (p: { name: string }) => (small ? called(p.name) : `${called(p.name)}  {v|${short(through(p.name))}}`), rich: { v: { color: INK_3, fontSize: 11 } } },
        emphasis: { focus: 'adjacency', lineStyle: { opacity: 0.6 } },
      },
    ],
  }
}
const sum = (list: Stream[]) => list.reduce((s, x) => s + x.value, 0)

/** Areas for sizes of many things of one kind. */
export function areas(items: { name: string; value: number; rows: [string, string][] }[]): EChartsCoreOption {
  return {
    tooltip: { ...tooltip, formatter: (p: { data: { name: string; rows?: [string, string][] } }) => (p.data.rows ? tip(p.data.name, p.data.rows) : '') },
    series: [
      {
        type: 'treemap',
        left: 8,
        right: 8,
        top: 6,
        bottom: 6,
        roam: false,
        nodeClick: false,
        breadcrumb: { show: false },
        data: items.map((i) => ({ name: i.name, value: i.value, rows: i.rows, itemStyle: { color: RAMP[1] } })),
        itemStyle: { borderColor: SURFACE, borderWidth: 1, gapWidth: 2, borderRadius: 3 },
        label: { color: '#fff', fontSize: 11, fontFamily: "'JetBrains Mono Variable', monospace", overflow: 'truncate' },
        emphasis: { itemStyle: { color: RAMP[2] } },
      },
    ],
  }
}

export interface DataTable {
  heads: string[]
  rows: (string | number)[][]
}

/** A chart in a module: legend when there are two or more series, and the same numbers as a table one click away. */
export function Figure({
  title,
  about,
  span = 'c6',
  legend,
  table,
  option,
  height,
  empty,
  tools,
  onPick,
  group,
  children,
}: {
  title: string
  about?: string
  span?: string
  legend?: { name: string; color: string; box?: boolean }[]
  table: () => DataTable
  option: EChartsCoreOption
  height?: number
  /** text instead of the chart when there is nothing to draw */
  empty?: string | false
  tools?: ReactNode
  onPick?: (p: Pick) => void
  group?: string
  children?: ReactNode
}) {
  const [asTable, setAsTable] = useState(false)
  const data = asTable ? table() : null
  return (
    <Module
      title={title}
      about={about}
      span={span}
      flush
      tools={
        <>
          {tools}
          {!empty && (
            <button className="btn quiet tiny" aria-pressed={asTable} onClick={() => setAsTable(!asTable)}>
              {asTable ? '차트' : '표'}
            </button>
          )}
        </>
      }
    >
      {empty ? (
        <div className="empty">{empty}</div>
      ) : data ? (
        <div className="tall" style={{ maxHeight: (height ?? 220) + 30 }}>
          <table>
            <thead>
              <tr>
                {data.heads.map((h, i) => (
                  <th key={h} className={i ? 'num' : undefined}>
                    {h}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {data.rows.map((r, i) => (
                <tr key={i}>
                  {r.map((c, j) => (
                    <td key={j} className={j ? 'num' : undefined}>
                      {typeof c === 'number' ? dec(c) : c}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : (
        <>
          {legend && legend.length > 1 && (
            <div className="legend" style={{ paddingTop: 0 }}>
              {legend.map((l) => (
                <span key={l.name}>
                  <i className={l.box ? 'box' : undefined} style={{ background: l.color }} />
                  {l.name}
                </span>
              ))}
            </div>
          )}
          <div style={{ padding: '4px 8px 10px' }}>
            <Chart option={option} height={height} label={title} group={group} onPick={onPick} />
          </div>
        </>
      )}
      {children}
    </Module>
  )
}
