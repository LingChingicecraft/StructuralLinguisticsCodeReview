-- 轻量请求客户端
local Client = {}
Client.__index = Client

-- new(transport)：transport(payload) 返回响应表
function Client.new(transport)
  return setmetatable({ transport = transport }, Client)
end

-- send(payload)：发送请求，成功返回响应正文，失败返回 nil 与错误码
function Client:send(payload)
  local resp = self.transport(payload)
  if resp.code == 0 then
    return resp.body
  end
  return nil, resp.code
end

-- retry(payload, times)：最多尝试 times 次，全部失败返回最后一次错误码；times 必须为正整数
function Client:retry(payload, times)
  local err
  for _ = 1, times do
    local body, code = self:send(payload)
    if code == nil then
      return body
    end
    err = code
  end
  return nil, err
end

return Client
