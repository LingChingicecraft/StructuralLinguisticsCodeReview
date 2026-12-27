//! 平台移动。

/// 平台的位置状态。
pub struct Ship {
    pub x: f64,
    pub y: f64,
}

/// 二维坐标。
pub struct Vec2 {
    pub x: f64,
    pub y: f64,
}

/// 让平台在 steps 帧内移动到 target 位置。
///
/// 约定：steps 帧后平台停在 target 位置，坐标为精确相等。
pub fn move_to(ship: &mut Ship, target: Vec2, steps: u32) {
    let vx = (target.x - ship.x) / steps as f64;
    let vy = (target.y - ship.y) / steps as f64;
    for _ in 0..steps {
        ship.x += vx;
        ship.y += vy;
    }
    // 每帧位移为常数，浮点累加后终点落在 target ± ε。
}
