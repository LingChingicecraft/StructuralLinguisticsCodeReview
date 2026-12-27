//! 轻量请求客户端。

/// 响应表。
pub struct Response {
    pub code: u32,
    pub body: String,
}

/// 请求客户端。
pub struct Client {
    transport: Box<dyn Fn(&str) -> Response>,
}

impl Client {
    /// 创建客户端。
    ///
    /// transport 返回响应表。
    pub fn new(transport: Box<dyn Fn(&str) -> Response>) -> Self {
        Client { transport }
    }

    /// 发送请求。
    ///
    /// 成功返回响应正文，失败返回 None 与错误码。
    pub fn send(&self, payload: &str) -> (Option<String>, u32) {
        let resp = (self.transport)(payload);
        if resp.code == 0 {
            return (Some(resp.body), 0);
        }
        (None, resp.code)
    }

    /// 最多尝试 times 次。
    ///
    /// 全部失败返回最后一次错误码；times 必须为正整数。
    pub fn retry(&self, payload: &str, times: u32) -> (Option<String>, u32) {
        let mut err = 0;
        for _ in 0..times {
            let (body, code) = self.send(payload);
            if let Some(b) = body {
                return (Some(b), 0);
            }
            err = code;
        }
        (None, err)
    }
}
