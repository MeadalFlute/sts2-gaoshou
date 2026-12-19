using Gaoshou.Patches;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;
using Settings = Gaoshou.Patches.GaoshouVisualSettings;
using Playback = Gaoshou.Patches.GaoshouAttackStyle.Playback;

namespace Gaoshou.Characters;

internal sealed class GaoshouMotion : IAnimationBackend, IAnimationTimingProvider
{
    private const string Root = Entry.ResPath + "/motion/";
    private readonly Node2D _node;
    private Playback? _active;
    private CardPlay? _volley;
    private bool _upper;
    private string _state = "idle";
    private string? _next;

    public Node OwnerNode => _node;
    public event Action<string>? Started;
    public event Action<string>? Completed;
    public event Action<string>? Interrupted;

    private GaoshouMotion(Node2D node)
    {
        _node = node;
        _node.Connect("finished", Callable.From(Finish));
        _node.TreeExiting += Detach;
    }

    private static Node2D Create(string file)
    {
        var script = ResourceLoader.Load<GDScript>(Root + file);
        if (script == null || !script.CanInstantiate() || script.New().AsGodotObject() is not Node2D node)
            throw new InvalidOperationException($"Cannot instantiate {file}");
        node.Name = "GaoshouMotion";
        return node;
    }

    public static ModAnimStateMachine? TryBuild(Node root)
    {
        Node2D? node = null;
        try
        {
            var sprite = root.GetNodeOrNull<Sprite2D>("%Visuals") ?? root.GetNodeOrNull<Sprite2D>("Visuals");
            if (sprite == null) throw new InvalidOperationException("Missing combat sprite");
            node = Create("combat.gd");
            sprite.AddChild(node);
            if (sprite.IsInsideTree() && !node.Get("ready_to_draw").AsBool())
                throw new InvalidOperationException("Rig did not initialize");
            var backend = new GaoshouMotion(node);
            bool Alive() => backend._state != "dead";
            var machine = ModAnimStateMachineBuilder.Create()
                .AddState("idle", true).AsInitial().Done()
                .AddState("attack").WithNext("idle").Done()
                .AddState("hit").WithNext("idle").Done()
                .AddState("dead").Done()
                .AddAnyState("Attack", "attack", Alive)
                .AddAnyState("Hit", "hit", Alive)
                .AddAnyState("Dead", "dead", Alive)
                .AddAnyState("Revive", "idle")
                .AddAnyState("Idle", "idle", Alive)
                .AddAnyState("Relaxed", "idle", Alive)
                .Build(backend);
            Entry.Logger.Info("[Motion] Hybrid combat attached.");
            return machine;
        }
        catch (Exception e)
        {
            node?.QueueFree();
            Entry.Logger.Warn($"[Motion] Falling back to static visuals: {e}");
            return null;
        }
    }

    public static void AttachPortrait(Node root, bool seated)
    {
        try
        {
            var sprite = root.GetNodeOrNull<Sprite2D>(seated ? "ControlRoot/Visuals" : "Visuals")
                ?? root.FindChild("Visuals", true, false) as Sprite2D;
            if (sprite == null || sprite.HasNode("GaoshouMotion")) return;
            var node = Create("portrait.gd");
            node.Call("bind_pose", seated ? Settings.RestTexturePath : Settings.ShopTexturePath, seated);
            sprite.AddChild(node);
        }
        catch (Exception e)
        {
            Entry.Logger.Warn($"[Motion] Keeping static portrait: {e}");
        }
    }

    public bool HasAnimation(string id) => id is "idle" or "attack" or "hit" or "dead";

    public void Play(string id, bool loop)
    {
        try
        {
            var previous = _state;
            if (previous != id && previous != "idle") Interrupted?.Invoke(previous);
            _state = id;
            _next = null;
            var play = id == "attack" ? GaoshouAttackStyle.CurrentPlayback : null;
            if (!ReferenceEquals(_active, play)) Detach();
            if (play != null)
            {
                _active = play;
                play.OnSettled = OnSettled;
                Contact(play, play.Settled + 1);
            }
            else if (id == "attack")
                _node.Call("cue", "punch", Settings.GuardHoldSeconds, Settings.GameFastModeScale);
            else
                _node.Call("cue", previous == "dead" ? "revive" : id, Settings.HurtHoldSeconds, 1f);
            Started?.Invoke(id);
        }
        catch (Exception e)
        {
            Entry.Logger.Warn($"[Motion] Skipped {id}: {e}");
        }
    }

    // TriggerAnim precedes damage. AddResultsInternal confirms the same hit,
    // or supplies a missing trigger on attacks that animate only once.
    private void OnSettled(Playback play)
    {
        if (ReferenceEquals(_active, play) && GodotObject.IsInstanceValid(_node))
            Contact(play, play.Settled);
    }

    private void Contact(Playback play, int index)
    {
        if (index <= play.Shown || index > play.Count) return;
        play.Shown = index;
        var command = play.Command;
        var scale = Settings.GameFastModeScale;
        if (play.IsDualSmg && command.CardPlay is { } volley)
        {
            if (!ReferenceEquals(_volley, volley)) _upper = true;
            _volley = volley;
            _node.Call("cue", "gun", Settings.GuardHoldSeconds, scale, _upper);
            _upper = !_upper;
        }
        else if (play.IsAoe)
            _node.Call("cue", "sweep", Settings.AoeHoldSeconds, scale);
        else
        {
            if (play.Count > 1)
                scale *= (float)Settings.ComboSpeedScaleDefault / Settings.ComboSpeedScale;
            _node.Call("cue", "punch", Settings.GuardHoldSeconds, scale);
        }
    }

    public void Queue(string id, bool loop) => _next = id;

    private void Finish()
    {
        var next = _next;
        _next = null;
        Completed?.Invoke(_state);
        if (next == null) return;
        _state = next;
        Started?.Invoke(next);
    }

    private void Detach()
    {
        if (_active != null) _active.OnSettled = null;
        _active = null;
    }

    public bool TryGetAnimationDuration(string id, out float seconds)
    {
        seconds = id == "dead" ? 1.70f : 0f;
        return seconds > 0;
    }

    public bool TryGetCurrentAnimationRemaining(out float seconds)
    {
        if (!TryGetAnimationDuration(_state, out seconds)) return false;
        seconds = Math.Max(0f, seconds - _node.Get("time").AsSingle());
        return true;
    }
}
