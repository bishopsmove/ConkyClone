-- conky.lua — your config. Save the file and it hot-reloads instantly.
--
-- Drawing (pen state is sticky, like Conky):
--   conky.color("#RRGGBB" | "#AARRGGBB")   -- hex, alpha optional
--   conky.color(r, g, b)                   -- channels 0..255
--   conky.color(r, g, b, a)                -- channels 0..255 (a = alpha)
--   conky.alpha(a)                         -- 0..255, sets ONLY the pen's alpha
--   conky.font(family, size)
--   conky.text(x, y, string)
--   conky.rect(x, y, w, h)                 -- filled
--   conky.stroke(x, y, w, h, thickness)    -- outline
--   conky.line(x1, y1, x2, y2, thickness)
--   conky.bar(x, y, w, h, pct)             -- pct 0..100
--
-- Transparency:
--   per-element  -> the alpha channel of the pen color (above)
--   whole window -> conky.opacity(o)        -- 0..1, multiplies everything
--
-- Layout / data:
--   conky.width(), conky.height()          -- surface size in DIPs
--   conky.cpu(), conky.mem_used(), conky.mem_total(), conky.mem_pct()
--   conky.uptime(), conky.host(), conky.time(fmt)

-- Fade the entire widget in/out as a whole (try 0.85, or 1.0 for none):
conky.opacity(1.0)

local X, Y     = 24, 24    -- panel top-left
local PAD      = 16
local PANEL_W  = 280
local PANEL_H  = 176
local BAR_W    = PANEL_W - PAD * 2

local function hms(s)
  return string.format("%dh %02dm", math.floor(s / 3600), math.floor((s % 3600) / 60))
end

function render()
  -- Translucent panel behind everything. The 'C0' is the alpha byte (~75%).
  conky.color("#C0101418")
  conky.rect(X, Y, PANEL_W, PANEL_H)
  -- subtle border: same pen, lower alpha
  conky.color("#40FFFFFF")
  conky.stroke(X, Y, PANEL_W, PANEL_H, 1)

  local cx = X + PAD
  local cy = Y + PAD

  -- Header
  conky.font("Consolas", 16)
  conky.color(136, 204, 255)            -- numeric RGB
  conky.text(cx, cy, conky.host())

  conky.font("Consolas", 12)
  conky.color(170, 170, 170)
  conky.alpha(180)                      -- same grey, slightly faded
  conky.text(cx, cy + 24, conky.time("dddd, MMM d   HH:mm:ss"))

  -- CPU
  local cpu = conky.cpu()
  conky.font("Consolas", 13)
  conky.color("#FFFFFF")
  conky.text(cx, cy + 56, string.format("CPU   %5.1f %%", cpu))
  conky.color("#88CCFF")
  conky.bar(cx, cy + 64, BAR_W, 8, cpu)

  -- Memory
  conky.color("#FFFFFF")
  conky.text(cx, cy + 92, string.format("MEM   %.0f / %.0f MB",
    conky.mem_used(), conky.mem_total()))
  conky.color("#A0E0A0")
  conky.bar(cx, cy + 100, BAR_W, 8, conky.mem_pct())

  -- Uptime
  conky.color("#FFFFFF")
  conky.alpha(120)                      -- dim footer via pen alpha
  conky.text(cx, cy + 128, "up " .. hms(conky.uptime()))
end
