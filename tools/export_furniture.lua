-- Exports KenshiShop furniture layouts to JSON for OutpostServices (Meitou).
-- Usage: texlua tools/export_furniture.lua <KenshiShop/scripts> <out dir>
-- Floors come from KenshiShop's own FloorPlan/FloorAssignment (same rules).
local scripts, out = arg[1], arg[2]
package.path = scripts .. '/?.lua;' .. package.path
local Layouts = require('Layouts')
local FloorPlan = require('FloorPlan')
local FloorAssignment = require('FloorAssignment')
local NAMES = {
  ['100-KenshiShop.mod']='Bar', ['101-KenshiShop.mod']='Engineering', ['102-KenshiShop.mod']='Armour',
  ['103-KenshiShop.mod']='Weapons', ['104-KenshiShop.mod']='Robotics', ['105-KenshiShop.mod']='Police',
  ['107-KenshiShop.mod']='Waystation',
}
local function num(v) return string.format('%.9g', v) end
local total = 0
for record, name in pairs(NAMES) do
  local layout = assert(Layouts[record], record)
  local plan = assert(FloorPlan.forShop(record), record)
  local rows = {}
  for i, item in ipairs(layout.objects) do
    local a = FloorAssignment.resolve(record, plan[i], nil)
    rows[#rows+1] = string.format('    {"index":%d,"id":"%s","p":[%s,%s,%s],"q":[%s,%s,%s,%s],"outside":%s,"sourceFloor":%d,"floor":%d,"roof":%s}',
      i, item.id, num(item.p[1]), num(item.p[2]), num(item.p[3]),
      num(item.q[1]), num(item.q[2]), num(item.q[3]), num(item.q[4]),
      tostring(item.outside == true), a.source, a.native, tostring(a.roof))
  end
  total = total + #rows
  local f = assert(io.open(out .. '/' .. name .. '/furniture.json', 'w'))
  f:write('{\n  "building":"' .. record .. '",\n  "source":"KenshiShop ' .. layout.name .. ' FurnitureData.lua",\n  "objects":[\n')
  f:write(table.concat(rows, ',\n'))
  f:write('\n  ]\n}\n')
  f:close()
  print(name, #rows)
end
print('total', total)
