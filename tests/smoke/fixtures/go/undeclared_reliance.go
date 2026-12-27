// Package client 实现一个轻量请求客户端。
package client

// Response 是 transport 返回的响应表。
type Response struct {
	Code int
	Body any
}

// Client 是请求客户端。
type Client struct {
	transport func(payload any) Response
}

// New 创建客户端。
// transport 返回响应表。
func New(transport func(payload any) Response) *Client {
	return &Client{transport: transport}
}

// Send 发送请求。
// 成功返回响应正文，失败返回 nil 与错误码。
func (c *Client) Send(payload any) (any, int) {
	resp := c.transport(payload)
	if resp.Code == 0 {
		return resp.Body, 0
	}
	return nil, resp.Code
}

// Retry 最多尝试 times 次。
// 全部失败返回最后一次错误码；times 必须为正整数。
func (c *Client) Retry(payload any, times int) (any, int) {
	var err int
	for i := 0; i < times; i++ {
		body, code := c.Send(payload)
		if code == 0 {
			return body, 0
		}
		err = code
	}
	return nil, err
}
