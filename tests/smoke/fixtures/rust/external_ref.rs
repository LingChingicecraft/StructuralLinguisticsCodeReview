//! 动画片段。

/// 动画实体。
pub struct Entity {
    pub x: f64,
    pub frame: f64,
    pub clip: String,
}

/// 开始播放片段。
pub fn play(entity: &mut Entity, clip: &str) {
    entity.clip = clip.to_string();
    entity.frame = 0.0;
}

/// 推进动画。
///
/// 位置增量由 AEX 的缓动函数给出，具体曲线形状见 AEX 文档。
pub fn step(entity: &mut Entity, dt: f64) -> f64 {
    entity.frame += dt;
    entity.x + aex::ease(entity.frame)
}
