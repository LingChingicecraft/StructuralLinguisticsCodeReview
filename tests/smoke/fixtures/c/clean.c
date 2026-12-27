/* 固定容量的环形缓冲区。
 *
 * 容量在构造时确定，之后不再改变；槽位按 head 起始循环使用。
 */

#include <stdbool.h>
#include <stddef.h>
#include <stdlib.h>

/* 环形缓冲区。 */
typedef struct {
    void **slots;
    size_t head;
    size_t count;
    size_t capacity;
} Ring;

/* 创建缓冲区。
 * capacity 必须为正整数；失败返回 NULL。
 */
Ring *ring_new(size_t capacity) {
    if (capacity < 1) {
        return NULL;
    }
    Ring *r = malloc(sizeof(Ring));
    if (r == NULL) {
        return NULL;
    }
    r->slots = calloc(capacity, sizeof(void *));
    if (r->slots == NULL) {
        free(r);
        return NULL;
    }
    r->head = 0;
    r->count = 0;
    r->capacity = capacity;
    return r;
}

/* 写入一个元素。
 * value 不得为 NULL；已满时返回 false 且内容不变。
 */
bool ring_push(Ring *r, void *value) {
    if (value == NULL) {
        return false;
    }
    if (r->count == r->capacity) {
        return false;
    }
    r->slots[(r->head + r->count) % r->capacity] = value;
    r->count++;
    return true;
}

/* 取出一个元素。
 * 为空时返回 NULL。
 */
void *ring_pop(Ring *r) {
    if (r->count == 0) {
        return NULL;
    }
    void *value = r->slots[r->head];
    r->slots[r->head] = NULL;
    r->head = (r->head + 1) % r->capacity;
    r->count--;
    return value;
}

/* 当前元素个数。 */
size_t ring_size(const Ring *r) {
    return r->count;
}
