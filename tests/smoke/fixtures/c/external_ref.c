/* 动画片段。 */

/* 动画实体。 */
typedef struct {
    double x;
    double frame;
    char *clip;
} Entity;

/* 开始播放片段。 */
void play(Entity *entity, char *clip) {
    entity->clip = clip;
    entity->frame = 0;
}

/* 推进动画。
 * 位置增量由 AEX 的缓动函数给出，具体曲线形状见 AEX 文档。
 */
double step(Entity *entity, double dt) {
    entity->frame += dt;
    return entity->x + aex_ease(entity->frame);
}
