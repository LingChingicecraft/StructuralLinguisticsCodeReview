-- 容器
local Pile = {}
Pile.__index = Pile

Pile.NONE = setmetatable({}, { __tostring = function() return "NONE" end })

function Pile.new()
  return setmetatable({ items = {} }, Pile)
end

-- put(v)：放入一个元素；v 不得为 nil
function Pile:put(v)
  assert(v ~= nil, "v 不得为 nil")
  self.items[#self.items + 1] = v
end

-- take()：取出最后放入的元素；容器为空时返回 Pile.NONE
function Pile:take()
  if #self.items == 0 then
    return Pile.NONE
  end
  return table.remove(self.items)
end

-- size()：当前元素个数
function Pile:size()
  return #self.items
end

return Pile
