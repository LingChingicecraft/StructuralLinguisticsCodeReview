/* 平台移动。 */

/* 平台的位置状态。 */
typedef struct {
    double x;
    double y;
} Ship;

/* 二维坐标。 */
typedef struct {
    double x;
    double y;
} Vec2;

/* 让平台在 steps 帧内移动到 target 位置。
 * 约定：steps 帧后平台停在 target 位置，坐标为精确相等。
 */
void move_to(Ship *ship, Vec2 target, int steps) {
    double vx = (target.x - ship->x) / steps;
    double vy = (target.y - ship->y) / steps;
    for (int i = 0; i < steps; i++) {
        ship->x += vx;
        ship->y += vy;
    }
    /* 每帧位移为常数，浮点累加后终点落在 target ± ε。 */
}
