/** Straight roads only: index.css moves the vehicles from corner to corner (`route-a` to `route-d`). Change both together. */
const routes = {
  a: 'M-40 180 L420 180 L560 320 L1040 320 L1180 180 L1640 180',
  b: 'M1640 740 L1080 740 L900 560 L460 560 L300 720 L-40 720',
  c: 'M260 -40 L260 250 L420 410 L420 940',
  d: 'M1360 940 L1360 620 L1240 500 L1240 -40',
}

const stops = [[420, 180], [1040, 320], [460, 560], [1080, 740], [260, 250], [1360, 620]]

const vehicles = [
  { route: 'a', tone: 'fleet', seconds: 46, start: 0.1 },
  { route: 'a', tone: 'company', seconds: 46, start: 0.6 },
  { route: 'b', tone: 'admin', seconds: 52, start: 0.35 },
  { route: 'b', tone: 'fleet', seconds: 52, start: 0.8 },
  { route: 'c', tone: 'company', seconds: 34, start: 0.5 },
  { route: 'd', tone: 'fleet', seconds: 38, start: 0.25 },
]

/** Soft light and a quiet road map behind every page. Only decoration. */
export function AppBackground() {
  return (
    <div className="app-background" aria-hidden="true">
      <span className="aurora aurora-green" />
      <span className="aurora aurora-blue" />
      <span className="aurora aurora-purple" />
      <svg viewBox="0 0 1600 900" preserveAspectRatio="xMidYMid slice">
        {Object.entries(routes).map(([name, path]) => <path key={name} d={path} />)}
        {stops.map(([x, y]) => <circle key={`${x}-${y}`} className="map-stop" cx={x} cy={y} r="5" />)}
        {vehicles.map(({ route, tone, seconds, start }) => (
          <g
            key={`${route}-${start}`}
            className={`map-vehicle tone-${tone}`}
            // A negative delay, so the vehicles are already on the road when the page opens.
            style={{ animation: `route-${route} ${seconds}s linear ${-seconds * start}s infinite` }}
          >
            <circle className="map-glow" r="11" />
            <circle r="4" />
          </g>
        ))}
      </svg>
    </div>
  )
}
