/* 容器。 */

#include <stddef.h>
#include <stdlib.h>

/* 容器。
 * 容量按需倍增；len 记录当前元素个数，cap 记录已分配槽位数。
 */
typedef struct {
    void **items;
    size_t len;
    size_t cap;
} Pile;

/* 创建容器。
 * 初始容量为 0，首次放入时再分配。
 */
Pile *pile_new(void) {
    Pile *p = malloc(sizeof(Pile));
    if (p == NULL) {
        return NULL;
    }
    p->items = NULL;
    p->len = 0;
    p->cap = 0;
    return p;
}

/* 放入一个元素。
 * 若已满，则把容量翻倍后再放入。
 */
void pile_put(Pile *p, void *v) {
    if (p->len == p->cap) {
        size_t new_cap = p->cap == 0 ? 1 : p->cap * 2;
        void **items = realloc(p->items, new_cap * sizeof(void *));
        if (items == NULL) {
            return;
        }
        p->items = items;
        p->cap = new_cap;
    }
    p->items[p->len] = v;
    p->len++;
}

/* 取出最后放入的元素；为空时返回 NULL。
 * 取出后 len 减一，但已分配的槽位不回收。
 */
void *pile_take(Pile *p) {
    if (p->len == 0) {
        return NULL;
    }
    p->len--;
    return p->items[p->len];
}

/* 当前元素个数。 */
size_t pile_size(const Pile *p) {
    return p->len;
}
