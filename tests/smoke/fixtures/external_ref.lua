-- 动画片段
local Anim = {}

-- play(entity, clip)：开始播放片段
function Anim.play(entity, clip)
  entity.clip = clip
  entity.frame = 0
end

-- step(entity, dt)：推进动画
-- 位置增量由 AEX 的缓动函数给出，具体曲线形状见 AEX 文档
function Anim.step(entity, dt)
  entity.frame = entity.frame + dt
  return entity.x + AEX.ease(entity.frame)
end

return Anim
