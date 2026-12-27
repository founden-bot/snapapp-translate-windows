-- A game of our own for RetroArch's Lua player: one picture at the size of an old console, and the next words while there is a file next.txt.
function lutro.conf(t) t.width = 256; t.height = 224 end
local pictures, frame, shown = {}, 0, 1
function lutro.load() pictures = { lutro.graphics.newImage("scene1.png"), lutro.graphics.newImage("scene2.png") } end
function lutro.update(dt) frame = frame + 1; local f = io.open("next.txt"); if f then f:close(); shown = 2 else shown = 1 end end
function lutro.draw() lutro.graphics.clear(); lutro.graphics.draw(pictures[shown], 0, 0) end
