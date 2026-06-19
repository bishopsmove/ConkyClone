using System;
using System.Collections.Generic;
using System.IO;
using NLua;

namespace ConkyClone;

/// <summary>
/// Owns the Lua state. Registers <see cref="ConkyApi"/>, lays a thin Lua table
/// over it so scripts call <c>conky.text(...)</c> (dot syntax, no <c>self</c>),
/// loads the user script, and watches it for hot reload.
/// </summary>
internal sealed class LuaHost : IDisposable
{
    private readonly ConkyApi _api = new();
    private readonly string _scriptPath;
    private readonly FileSystemWatcher? _watcher;

    private Lua _lua = null!;
    private LuaFunction? _renderFn;
    private volatile bool _reloadRequested;
    private string? _lastError;

    /// <summary>Window opacity requested by the script via conky.opacity(), or null.</summary>
    public double? WindowOpacity => _api.WindowOpacity;

    /// <summary>Feed the current surface size so conky.width()/height() work.</summary>
    public void SetViewport(double w, double h) => _api.SetViewport(w, h);

    // Maps the clean Lua name -> the ConkyApi method invoked via `__c:Method`.
    private const string Bootstrap = """
        conky = {
          -- color() takes a hex string, OR r,g,b, OR r,g,b,a  (channels 0..255)
          color = function(a, b, c, d)
            if type(a) == "string" then        __c:ColorHex(a)
            elseif d ~= nil then                __c:ColorRgba(a, b, c, d)
            elseif c ~= nil then                __c:ColorRgb(a, b, c)
            end
          end,
          alpha      = function(a)             __c:Alpha(a)         end,  -- 0..255, pen alpha
          opacity    = function(o)             __c:Opacity(o)       end,  -- 0..1, whole window
          font       = function(f, s)          __c:Font(f, s)       end,
          text       = function(x, y, s)       __c:Text(x, y, s)    end,
          rect       = function(x, y, w, h)    __c:Rect(x, y, w, h) end,
          stroke     = function(x, y, w, h, t) __c:Stroke(x, y, w, h, t) end,
          line       = function(x1,y1,x2,y2,t) __c:Line(x1,y1,x2,y2,t)   end,
          bar        = function(x, y, w, h, p) __c:Bar(x, y, w, h, p)    end,

          cpu        = function()  return __c:Cpu()      end,
          mem_used   = function()  return __c:MemUsed()  end,
          mem_total  = function()  return __c:MemTotal() end,
          mem_pct    = function()  return __c:MemPct()   end,
          uptime     = function()  return __c:Uptime()   end,
          host       = function()  return __c:Host()     end,
          time       = function(f) return __c:Time(f or "") end,
          width      = function()  return __c:Width()    end,
          height     = function()  return __c:Height()   end,
        }
        """;

    public LuaHost(string scriptPath)
    {
        _scriptPath = Path.GetFullPath(scriptPath);
        BuildState();
        LoadScript();

        var dir = Path.GetDirectoryName(_scriptPath);
        var file = Path.GetFileName(_scriptPath);
        if (dir is not null)
        {
            _watcher = new FileSystemWatcher(dir, file)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
            _watcher.Changed += (_, _) => _reloadRequested = true;
        }
    }

    private void BuildState()
    {
        _lua = new Lua();
        _lua.LoadCLRPackage();
        _lua["__c"] = _api;
        _lua.DoString(Bootstrap);
    }

    private void LoadScript()
    {
        try
        {
            _lua.DoString(File.ReadAllText(_scriptPath), Path.GetFileName(_scriptPath));
            _renderFn = _lua["render"] as LuaFunction;
            _lastError = _renderFn is null ? "script defines no global render() function" : null;
        }
        catch (Exception ex)
        {
            _renderFn = null;
            _lastError = ex.Message;
        }
    }

    /// <summary>
    /// Produce one frame of draw commands. Never throws — Lua errors are
    /// caught and surfaced as on-screen text so you can iterate without the
    /// app dying.
    /// </summary>
    public IReadOnlyList<DrawCmd> Render()
    {
        if (_reloadRequested)
        {
            _reloadRequested = false;
            LoadScript();
        }

        _api.BeginFrame();

        if (_lastError is not null)
        {
            _api.ColorHex("#FF6B6B");
            _api.Font("Consolas", 13);
            _api.Text(12, 16, "Lua: " + _lastError);
            return _api.Frame;
        }

        try
        {
            _renderFn?.Call();
        }
        catch (Exception ex)
        {
            _api.ColorHex("#FF6B6B");
            _api.Font("Consolas", 13);
            _api.Text(12, 16, "Lua error: " + ex.Message);
        }

        return _api.Frame;
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _renderFn?.Dispose();
        _lua.Dispose();
    }
}
