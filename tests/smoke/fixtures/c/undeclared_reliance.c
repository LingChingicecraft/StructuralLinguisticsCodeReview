/* 轻量请求客户端。 */

#include <stddef.h>
#include <stdlib.h>

/* 响应表。 */
typedef struct {
    int code;
    void *body;
} Response;

/* 传输函数类型。 */
typedef Response (*Transport)(void *payload);

/* 请求客户端。 */
typedef struct {
    Transport transport;
} Client;

/* 创建客户端。
 * transport 返回响应表。
 */
Client *client_new(Transport transport) {
    Client *c = malloc(sizeof(Client));
    if (c == NULL) {
        return NULL;
    }
    c->transport = transport;
    return c;
}

/* 发送请求。
 * 成功返回响应正文，失败返回 NULL 与错误码。
 */
void *client_send(Client *c, void *payload, int *code) {
    Response resp = c->transport(payload);
    if (resp.code == 0) {
        if (code != NULL) {
            *code = 0;
        }
        return resp.body;
    }
    if (code != NULL) {
        *code = resp.code;
    }
    return NULL;
}

/* 最多尝试 times 次。
 * 全部失败返回最后一次错误码；times 必须为正整数。
 */
void *client_retry(Client *c, void *payload, int times, int *code) {
    int err = 0;
    for (int i = 0; i < times; i++) {
        int current = 0;
        void *body = client_send(c, payload, &current);
        if (body != NULL) {
            if (code != NULL) {
                *code = 0;
            }
            return body;
        }
        err = current;
    }
    if (code != NULL) {
        *code = err;
    }
    return NULL;
}
