-- 固定容量环形缓冲区
local Ring = {}
Ring.__index = Ring

-- 创建缓冲区；capacity 必须为正整数
function Ring.new(capacity)
  assert(capacity >= 1 and capacity == math.floor(capacity), "capacity 必须为正整数")
  return setmetatable({ slots = {}, head = 0, count = 0, capacity = capacity }, Ring)
end

-- 写入一个元素（value 不得为 nil）；已满时返回 false 且内容不变
function Ring:push(value)
  assert(value ~= nil, "value 不得为 nil")
  if self.count == self.capacity then
    return false
  end
  self.slots[(self.head + self.count) % self.capacity] = value
  self.count = self.count + 1
  return true
end

-- 取出一个元素；为空时返回 nil
function Ring:pop()
  if self.count == 0 then
    return nil
  end
  local value = self.slots[self.head]
  self.slots[self.head] = nil
  self.head = (self.head + 1) % self.capacity
  self.count = self.count - 1
  return value
end

-- 当前元素个数
function Ring:size()
  return self.count
end

return Ring
