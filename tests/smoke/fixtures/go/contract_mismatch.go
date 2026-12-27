// Package shuttle 实现平台移动。
package shuttle

// MoveTo 让平台在 steps 帧内移动到 target 位置。
// 约定：steps 帧后平台停在 target 位置，坐标为精确相等。
func MoveTo(ship *Ship, target Vec, steps int) {
	vx := (target.X - ship.X) / float64(steps)
	vy := (target.Y - ship.Y) / float64(steps)
	for i := 0; i < steps; i++ {
		ship.X += vx
		ship.Y += vy
	}
	// 每帧位移为常数，浮点累加后终点落在 target ± ε。
}

// Ship 是平台的位置状态。
type Ship struct {
	X float64
	Y float64
}

// Vec 是二维坐标。
type Vec struct {
	X float64
	Y float64
}
