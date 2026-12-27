// Package anim 实现动画片段。
package anim

// Entity 是动画实体。
type Entity struct {
	X     float64
	Frame float64
	Clip  string
}

// Play 开始播放片段。
func Play(entity *Entity, clip string) {
	entity.Clip = clip
	entity.Frame = 0
}

// Step 推进动画。
// 位置增量由 AEX 的缓动函数给出，具体曲线形状见 AEX 文档。
func Step(entity *Entity, dt float64) float64 {
	entity.Frame += dt
	return entity.X + aexEase(entity.Frame)
}
