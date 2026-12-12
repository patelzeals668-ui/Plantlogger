import {
  CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis,
} from 'recharts'

type TrendChartProps = {
  points: { time: string; value: number | null }[]
}

export default function TrendChart({ points }: TrendChartProps) {
  return (
    <ResponsiveContainer width="100%" height="100%">
      <LineChart data={points} margin={{ top: 10, right: 12, bottom: 0, left: -16 }}>
        <CartesianGrid stroke="#edf1f5" vertical={false} />
        <XAxis dataKey="time" tickLine={false} axisLine={false} tick={{ fill: '#8b98a8', fontSize: 11 }} minTickGap={24} />
        <YAxis tickLine={false} axisLine={false} tick={{ fill: '#8b98a8', fontSize: 11 }} />
        <Tooltip contentStyle={{ border: '1px solid #e8edf2', borderRadius: 9, boxShadow: '0 6px 20px #14233814' }} />
        <Line type="monotone" dataKey="value" stroke="#3478c8" strokeWidth={2.3} dot={false} activeDot={{ r: 4 }} connectNulls={false} />
      </LineChart>
    </ResponsiveContainer>
  )
}
