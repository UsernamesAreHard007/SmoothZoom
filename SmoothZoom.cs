using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using HarmonyLib;

// Smooth zoom for Aurora C# 3.3.1.
// The game still decides how far each wheel notch or button press zooms. This mod only
// draws the steps in between instead of jumping straight there.

namespace SmoothZoom
{
    public class SmoothZoom : AuroraPatch.Patch
    {
        public override string Description => "Smooth zooming on the tactical, galactic and 3D maps.";

        protected override void Loaded(Harmony harmony)
        {
            Zoom.Log = LogInfo;
            Zoom.LogProblem = LogError;
            Zoom.Install(harmony, AuroraAssembly);
        }
    }

    public static class Zoom
    {
        // Smaller is snappier, larger is floatier (milliseconds).
        public const double Smoothness = 55.0;

        public static Action<string> Log = s => { };
        public static Action<string> LogProblem = s => { };

        private class Animation
        {
            public double Target;
            public Func<double> Get;
            public Action<double> Set;
            public Func<bool> Redraw;   // false when there is no longer anything to draw
            public readonly Stopwatch Clock = Stopwatch.StartNew();
        }

        private static readonly Dictionary<object, Animation> Active = new Dictionary<object, Animation>();
        private static Timer _timer;

        private static FieldInfo _scale, _gameOfMap, _systemOfMap, _galScale, _galHu, _galH7, _galOfForm, _threeD;
        private static FieldInfo _baseHu, _baseH7;
        private static MethodInfo _rebuild;
        private static Type _tacticalMap, _galacticMap, _threeDMap;

        public static void Install(Harmony harmony, Assembly aurora)
        {
            _tacticalMap = aurora.GetType("l3");
            _galacticMap = aurora.GetType("bg");
            _threeDMap = aurora.GetType("bh");
            Type game = aurora.GetType("a3"), view = aurora.GetType("lc"), race = aurora.GetType("aj");
            Type settings = aurora.GetType("l4"), command = aurora.GetType("co");

            // Tactical map
            Try("tactical map", () =>
            {
                _scale = Need(view, "ae");
                _gameOfMap = Need(_tacticalMap, "a");
                _systemOfMap = Need(_tacticalMap, "e");
                _rebuild = AccessTools.Method(game, "bm", new[] { view });
                if (_rebuild == null) throw new MissingMethodException("a3.bm");
                Hook(harmony, AccessTools.Method(game, "a6", new[] { command, view }), "Tactical");
            });

            // Galactic map
            Try("galactic map", () =>
            {
                _galScale = Need(race, "ht");
                _galHu = Need(race, "hu");
                _galH7 = Need(race, "h7");
                _baseHu = Need(settings, "e");
                _baseH7 = Need(settings, "f");
                _galOfForm = Need(_galacticMap, "c");
                Hook(harmony, AccessTools.Method(race, "ck", new[] { typeof(bool) }), "Galactic");
            });

            // 3D galactic view
            Try("3D map", () =>
            {
                _threeD = Need(_threeDMap, "f");
                Hook(harmony, AccessTools.Method(_threeDMap, "a", new[] { typeof(object), typeof(MouseEventArgs) }), "ThreeD");
            });
        }

        private static void Try(string what, Action install)
        {
            try
            {
                install();
                Log("[SmoothZoom] " + what + " ready.");
            }
            catch (Exception e)
            {
                LogProblem("[SmoothZoom] " + what + " left as it was: " + e.Message);
            }
        }

        private static FieldInfo Need(Type type, string name)
        {
            FieldInfo field = AccessTools.Field(type, name);
            if (field == null) throw new MissingFieldException(type == null ? "?" : type.Name, name);
            return field;
        }

        private static void Hook(Harmony harmony, MethodInfo method, string name)
        {
            if (method == null) throw new MissingMethodException(name);
            harmony.Patch(method,
                prefix: new HarmonyMethod(typeof(Zoom), name + "Before"),
                postfix: new HarmonyMethod(typeof(Zoom), name + "After"));
        }

        // ------------------------------------------------------------------ Tactical map

        public static void TacticalBefore(object[] __args, out double __state)
        {
            object view = __args[1];
            __state = Begin(view, () => (double)_scale.GetValue(view));
        }

        public static void TacticalAfter(object __instance, object[] __args, double __state)
        {
            object view = __args[1];
            Glide(view, __state,
                () => (double)_scale.GetValue(view),
                value => _scale.SetValue(view, value),
                () => RedrawTactical(__instance, view));
        }

        public static Func<object, object, bool> RedrawTactical = (game, view) =>
        {
            foreach (Form form in Application.OpenForms.Cast<Form>().ToArray())
            {
                if (form.GetType() != _tacticalMap || _gameOfMap.GetValue(form) != game) continue;
                if (_systemOfMap.GetValue(form) != view) return false;   // switched system
                _rebuild.Invoke(game, new[] { view });
                form.Invalidate();
                form.Update();
                return true;
            }
            return false;
        };

        // ------------------------------------------------------------------ Galactic map

        public static void GalacticBefore(object __instance, out double __state)
        {
            __state = Begin(__instance, () => (double)_galScale.GetValue(__instance));
        }

        public static void GalacticAfter(object __instance, double __state)
        {
            Glide(__instance, __state,
                () => (double)_galScale.GetValue(__instance),
                value =>
                {
                    _galScale.SetValue(__instance, value);
                    _galHu.SetValue(__instance, (double)_baseHu.GetValue(null) * value);
                    _galH7.SetValue(__instance, (float)((double)_baseH7.GetValue(null) * value));
                },
                () => RedrawGalactic(__instance));
        }

        public static Func<object, bool> RedrawGalactic = race =>
        {
            bool drawn = false;
            foreach (Form form in Application.OpenForms.Cast<Form>().ToArray())
            {
                if (form.GetType() != _galacticMap || _galOfForm.GetValue(form) != race) continue;
                form.Invalidate();
                form.Update();
                drawn = true;
            }
            return drawn;
        };

        // ------------------------------------------------------------------ 3D view

        public static void ThreeDBefore(object __instance, out double __state)
        {
            __state = Begin(__instance, () => (double)_threeD.GetValue(__instance));
        }

        public static void ThreeDAfter(object __instance, double __state)
        {
            var form = (Form)__instance;
            Glide(form, __state,
                () => (double)_threeD.GetValue(form),
                value => _threeD.SetValue(form, value),
                () =>
                {
                    if (form.IsDisposed) return false;
                    form.Invalidate();
                    form.Update();
                    return true;
                });
        }

        // ------------------------------------------------------------------ Animation

        // Returns the zoom on screen now. If it is still moving, the game is then given the
        // destination to work from, so its own limits and further notches behave as normal.
        private static double Begin(object key, Func<double> get)
        {
            double shown = get();
            Animation running;
            if (Active.TryGetValue(key, out running)) running.Set(running.Target);
            return shown;
        }

        private static void Glide(object key, double shown, Func<double> get, Action<double> set, Func<bool> redraw)
        {
            try
            {
                double target = get();
                if (shown <= 0 || target <= 0 || target == shown)
                {
                    Active.Remove(key);   // nothing to move: panning, or at a limit
                    return;
                }

                Active[key] = new Animation { Target = target, Get = get, Set = set, Redraw = redraw };
                // The game redraws straight after this, so show the first step right away.
                set(Step(shown, target, 16));

                if (_timer == null)
                {
                    _timer = new Timer { Interval = 15 };
                    _timer.Tick += Tick;
                }
                _timer.Start();
            }
            catch (Exception e)
            {
                LogProblem("[SmoothZoom] " + e);
            }
        }

        // Moves a share of the remaining distance, measured as a ratio so that zooming in
        // and out feel the same. Based on elapsed time, so a slow map takes fewer, bigger steps.
        private static double Step(double current, double target, double milliseconds)
        {
            double share = 1 - Math.Exp(-milliseconds / Smoothness);
            return current * Math.Pow(target / current, share);
        }

        private static void Tick(object sender, EventArgs e)
        {
            foreach (var pair in Active.ToArray())
            {
                Animation animation = pair.Value;
                try
                {
                    double next = Step(animation.Get(), animation.Target, animation.Clock.Elapsed.TotalMilliseconds);
                    animation.Clock.Restart();
                    bool arrived = Math.Abs(Math.Log(animation.Target / next)) < 0.005;
                    animation.Set(arrived ? animation.Target : next);   // ends exactly on the game's value
                    if (!animation.Redraw())
                    {
                        animation.Set(animation.Target);
                        arrived = true;
                    }
                    if (arrived) Active.Remove(pair.Key);
                }
                catch (Exception ex)
                {
                    Active.Remove(pair.Key);
                    LogProblem("[SmoothZoom] " + ex);
                }
            }
            if (Active.Count == 0) _timer.Stop();
        }
    }
}
