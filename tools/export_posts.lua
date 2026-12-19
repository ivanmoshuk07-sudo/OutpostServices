-- Exports KenshiShop's AI nodes (Core/NPC/PostData.lua: shopkeeper, general and guard nodes of the vanilla layouts) to JSON for OutpostServices.
-- Usage: texlua tools/export_posts.lua <KenshiShop/scripts> <out dir>
-- kind: 0 shopkeeper, 1 general, 2 guard post (as Meitou's TownBuildings.NodeKind); p relative to the building, q (w,x,y,z).
local scripts, out = arg[1], arg[2]
package.path = scripts .. '/?.lua;' .. package.path
local Posts = require('Core.NPC.PostData')
local NAMES = { bar='Bar', engineering='Engineering', armour='Armour', weapons='Weapons', robotics='Robotics', police='Police', waystation='Waystation' }
local function num(v) return string.format('%.9g', v) end
for key, name in pairs(NAMES) do
  local rows = {}
  for i, n in ipairs(Posts[key] or {}) do
    rows[#rows+1] = string.format('    {"index":%d,"source":"%s","id":"%s","kind":%d,"floor":%d,"p":[%s,%s,%s],"q":[%s,%s,%s,%s]}',
      i, n.source, n.id, n.kind, n.floor, num(n.p[1]), num(n.p[2]), num(n.p[3]), num(n.q[1]), num(n.q[2]), num(n.q[3]), num(n.q[4]))
  end
  local f = assert(io.open(out .. '/' .. name .. '/posts.json', 'w'))
  f:write('{\n  "source":"KenshiShop Core/NPC/PostData.lua ' .. key .. '",\n  "nodes":[\n' .. table.concat(rows, ',\n') .. '\n  ]\n}\n')
  f:close()
  print(name, #rows)
end
