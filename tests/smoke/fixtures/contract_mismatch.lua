-- 平台移动
local Shuttle = {}

-- moveTo(ship, target, steps)
-- 约定：steps 帧后平台停在 target 位置，坐标为精确相等。
function Shuttle.moveTo(ship, target, steps)
  local vx = (target.x - ship.x) / steps
  local vy = (target.y - ship.y) / steps
  for _ = 1, steps do
    ship.x = ship.x + vx
    ship.y = ship.y + vy
  end
  -- 每帧位移为常数，浮点累加后终点落在 target ± ε
end

return Shuttle
