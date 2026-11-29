using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class Lab3AnimationBuilder
{
    public const string AnimDir = "Assets/Animations";
    public const string SquirrelRigPath = "SquirrelRig";

    public static AnimatorController PlayerController { get; private set; }
    public static AnimatorController LeverController { get; private set; }
    public static AnimatorController DoorController { get; private set; }
    public static AnimatorController EnemyController { get; private set; }

    struct Curve
    {
        public string path;
        public string property;
        public bool linear;
        public float[] timeValues;
    }

    static Curve C(string path, string property, params float[] timeValues)
    {
        return new Curve { path = path, property = property, timeValues = timeValues };
    }

    static Curve L(string path, string property, params float[] timeValues)
    {
        return new Curve { path = path, property = property, linear = true, timeValues = timeValues };
    }

    public static void CreateAll()
    {
        EnsureFolder("Assets", "Animations");
        EnsureFolder(AnimDir, "Squirrel");
        EnsureFolder(AnimDir, "Objects");

        CreatePlayerAnimations();
        CreateLeverAnimations();
        CreateDoorAnimations();
        CreateEnemyAnimations();
        AssetDatabase.SaveAssets();
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    static AnimationClip SaveClip(string folder, string name, bool loop, IEnumerable<Curve> curves)
    {
        string path = AnimDir + "/" + folder + "/" + name + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip { name = name };
            AssetDatabase.CreateAsset(clip, path);
        }
        clip.ClearCurves();
        clip.frameRate = 30f;

        foreach (Curve curve in curves)
        {
            AnimationCurve animationCurve = new AnimationCurve();
            for (int i = 0; i + 1 < curve.timeValues.Length; i += 2)
            {
                animationCurve.AddKey(new Keyframe(curve.timeValues[i], curve.timeValues[i + 1]));
            }
            for (int i = 0; i < animationCurve.length; i++)
            {
                AnimationUtility.TangentMode mode = curve.linear ? AnimationUtility.TangentMode.Linear : AnimationUtility.TangentMode.ClampedAuto;
                AnimationUtility.SetKeyLeftTangentMode(animationCurve, i, mode);
                AnimationUtility.SetKeyRightTangentMode(animationCurve, i, mode);
            }
            EditorCurveBinding binding = EditorCurveBinding.FloatCurve(curve.path, typeof(Transform), curve.property);
            AnimationUtility.SetEditorCurve(clip, binding, animationCurve);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static readonly string[] TransformProperties =
    {
        "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
        "localEulerAnglesRaw.x", "localEulerAnglesRaw.y", "localEulerAnglesRaw.z",
        "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z"
    };

    static AnimationClip SquirrelClip(string name, bool loop, float length, params Curve[] curves)
    {
        Dictionary<string, Curve> byProperty = new Dictionary<string, Curve>();
        foreach (Curve curve in curves) byProperty[curve.property] = curve;

        List<Curve> all = new List<Curve>();
        foreach (string property in TransformProperties)
        {
            if (byProperty.TryGetValue(property, out Curve curve))
            {
                curve.path = SquirrelRigPath;
                all.Add(curve);
                continue;
            }
            float neutral = property.StartsWith("m_LocalScale") ? 1f : 0f;
            all.Add(C(SquirrelRigPath, property, 0f, neutral, length, neutral));
        }
        return SaveClip("Squirrel", name, loop, all);
    }

    const string R = SquirrelRigPath;
    const string PX = "m_LocalPosition.x", PY = "m_LocalPosition.y", PZ = "m_LocalPosition.z";
    const string RX = "localEulerAnglesRaw.x", RY = "localEulerAnglesRaw.y", RZ = "localEulerAnglesRaw.z";
    const string SX = "m_LocalScale.x", SY = "m_LocalScale.y", SZ = "m_LocalScale.z";

    static void CreatePlayerAnimations()
    {
        AnimationClip idle = SquirrelClip("Squirrel_Idle", true, 2f,
            C(R, SY, 0f, 1f, 1f, 1.05f, 2f, 1f),
            C(R, SX, 0f, 1f, 1f, 0.97f, 2f, 1f),
            C(R, SZ, 0f, 1f, 1f, 0.97f, 2f, 1f),
            C(R, RY, 0f, 0f, 0.5f, -6f, 1.5f, 6f, 2f, 0f));

        AnimationClip walk = SquirrelClip("Squirrel_Walk", true, 0.5f,
            C(R, PY, 0f, 0f, 0.125f, 0.12f, 0.25f, 0f, 0.375f, 0.12f, 0.5f, 0f),
            C(R, RZ, 0f, -5f, 0.25f, 5f, 0.5f, -5f),
            C(R, RX, 0f, 4f, 0.125f, -3f, 0.25f, 4f, 0.375f, -3f, 0.5f, 4f));

        AnimationClip run = SquirrelClip("Squirrel_Run", true, 0.36f,
            C(R, PY, 0f, 0f, 0.18f, 0.3f, 0.36f, 0f),
            C(R, RX, 0f, 18f, 0.18f, 6f, 0.36f, 18f),
            C(R, SY, 0f, 0.85f, 0.18f, 1.12f, 0.36f, 0.85f),
            C(R, SZ, 0f, 1.1f, 0.18f, 0.95f, 0.36f, 1.1f));

        AnimationClip sneak = SquirrelClip("Squirrel_Sneak", true, 1.2f,
            C(R, PY, 0f, -0.15f, 0.3f, -0.12f, 0.6f, -0.15f, 0.9f, -0.12f, 1.2f, -0.15f),
            C(R, SY, 0f, 0.85f, 1.2f, 0.85f),
            C(R, RY, 0f, -10f, 0.6f, 10f, 1.2f, -10f),
            C(R, RX, 0f, 6f, 1.2f, 6f));

        AnimationClip crouch = SquirrelClip("Squirrel_Crouch", true, 1.5f,
            C(R, PY, 0f, -0.2f, 1.5f, -0.2f),
            C(R, SY, 0f, 0.8f, 0.75f, 0.76f, 1.5f, 0.8f),
            C(R, SX, 0f, 1.08f, 1.5f, 1.08f),
            C(R, RZ, 0f, 0f, 0.6f, 0f, 0.7f, 4f, 0.8f, -4f, 0.9f, 0f, 1.5f, 0f));

        AnimationClip jump = SquirrelClip("Squirrel_Jump", false, 0.3f,
            C(R, SY, 0f, 0.75f, 0.12f, 1.25f, 0.3f, 1.1f),
            C(R, SX, 0f, 1.15f, 0.12f, 0.9f, 0.3f, 0.95f),
            C(R, RX, 0f, 10f, 0.3f, -20f));

        AnimationClip fall = SquirrelClip("Squirrel_Glide", true, 0.6f,
            C(R, SX, 0f, 1.3f, 0.3f, 1.25f, 0.6f, 1.3f),
            C(R, SY, 0f, 0.85f, 0.6f, 0.85f),
            C(R, RX, 0f, 12f, 0.6f, 12f),
            C(R, RZ, 0f, -6f, 0.3f, 6f, 0.6f, -6f));

        AnimationClip land = SquirrelClip("Squirrel_Land", false, 0.25f,
            C(R, SY, 0f, 0.65f, 0.1f, 0.75f, 0.25f, 1f),
            C(R, SX, 0f, 1.25f, 0.25f, 1f),
            C(R, SZ, 0f, 1.2f, 0.25f, 1f),
            C(R, PY, 0f, -0.15f, 0.25f, 0f));

        AnimationClip attack = SquirrelClip("Squirrel_Attack", false, 0.35f,
            C(R, PZ, 0f, 0f, 0.08f, -0.15f, 0.15f, 0.55f, 0.35f, 0f),
            C(R, RX, 0f, 0f, 0.08f, -15f, 0.15f, 30f, 0.35f, 0f),
            C(R, SZ, 0f, 1f, 0.15f, 1.2f, 0.35f, 1f));

        AnimationClip dash = SquirrelClip("Squirrel_Dash", false, 0.25f,
            L(R, RZ, 0f, 0f, 0.25f, 360f),
            C(R, SZ, 0f, 1f, 0.1f, 1.35f, 0.25f, 1f),
            C(R, SY, 0f, 1f, 0.1f, 0.8f, 0.25f, 1f));

        AnimationClip hurt = SquirrelClip("Squirrel_Hurt", false, 0.4f,
            C(R, RY, 0f, 0f, 0.08f, -25f, 0.16f, 20f, 0.24f, -10f, 0.4f, 0f),
            C(R, PZ, 0f, 0f, 0.1f, -0.3f, 0.4f, 0f),
            C(R, SY, 0f, 1f, 0.08f, 0.8f, 0.4f, 1f));

        AnimationClip interact = SquirrelClip("Squirrel_Interact", false, 0.6f,
            C(R, RX, 0f, 0f, 0.2f, 35f, 0.4f, 35f, 0.6f, 0f),
            C(R, PZ, 0f, 0f, 0.2f, 0.2f, 0.4f, 0.2f, 0.6f, 0f),
            C(R, PY, 0f, 0f, 0.2f, -0.1f, 0.6f, 0f));

        AnimationClip collect = SquirrelClip("Squirrel_Collect", false, 0.6f,
            L(R, RY, 0f, 0f, 0.6f, 360f),
            C(R, PY, 0f, 0f, 0.3f, 0.5f, 0.6f, 0f),
            C(R, SY, 0f, 1f, 0.3f, 1.15f, 0.6f, 1f));

        AnimationClip death = SquirrelClip("Squirrel_Death", false, 0.6f,
            C(R, RZ, 0f, 0f, 0.5f, 180f, 0.6f, 180f),
            C(R, PY, 0f, 0f, 0.2f, 0.4f, 0.5f, 0.1f, 0.6f, 0.1f),
            C(R, SY, 0f, 1f, 0.6f, 0.9f));

        string path = AnimDir + "/Squirrel/SquirrelAnimator.controller";
        AnimatorController controller = NewController(path);

        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("AnimSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("AirTime", AnimatorControllerParameterType.Float);
        controller.AddParameter("isWalking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("isRunning", AnimatorControllerParameterType.Bool);
        controller.AddParameter("isSneaking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("isCrouching", AnimatorControllerParameterType.Bool);
        controller.AddParameter("isGrounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("isDead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("jumped", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dash", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Interact", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Collect", AnimatorControllerParameterType.Trigger);

        AnimatorControllerParameter[] parameters = controller.parameters;
        foreach (AnimatorControllerParameter parameter in parameters)
        {
            if (parameter.name == "isGrounded") parameter.defaultBool = true;
            if (parameter.name == "AnimSpeed") parameter.defaultFloat = 1f;
        }
        controller.parameters = parameters;

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        sm.anyStatePosition = new Vector3(20f, 400f, 0f);
        sm.entryPosition = new Vector3(20f, 120f, 0f);
        sm.exitPosition = new Vector3(900f, 120f, 0f);

        AnimatorState sIdle = State(sm, "Idle", idle, 250, 120);
        AnimatorState sWalk = State(sm, "Walk", walk, 500, 40);
        AnimatorState sRun = State(sm, "Run", run, 750, 40);
        AnimatorState sSneak = State(sm, "Sneak", sneak, 500, 200);
        AnimatorState sCrouch = State(sm, "Crouch", crouch, 250, 260);
        AnimatorState sJump = State(sm, "Jump", jump, 250, 520);
        AnimatorState sFall = State(sm, "Glide", fall, 500, 520);
        AnimatorState sLand = State(sm, "Land", land, 750, 520);
        AnimatorState sAttack = State(sm, "Attack", attack, 250, 640);
        AnimatorState sDash = State(sm, "Dash", dash, 500, 640);
        AnimatorState sHurt = State(sm, "Hurt", hurt, 750, 640);
        AnimatorState sInteract = State(sm, "Interact", interact, 250, 760);
        AnimatorState sCollect = State(sm, "Collect", collect, 500, 760);
        AnimatorState sDeath = State(sm, "Death", death, 750, 760);
        sm.defaultState = sIdle;

        sWalk.speedParameterActive = true;
        sWalk.speedParameter = "AnimSpeed";
        sRun.speedParameterActive = true;
        sRun.speedParameter = "AnimSpeed";

        Cond(sIdle, sWalk, 0.12f, ("isWalking", true));
        Cond(sWalk, sIdle, 0.15f, ("isWalking", false));
        Cond(sWalk, sRun, 0.12f, ("isRunning", true));
        Cond(sRun, sWalk, 0.15f, ("isRunning", false));
        Cond(sIdle, sRun, 0.12f, ("isRunning", true));
        Cond(sRun, sIdle, 0.15f, ("isWalking", false));
        Cond(sWalk, sSneak, 0.15f, ("isSneaking", true));
        Cond(sSneak, sWalk, 0.15f, ("isSneaking", false));
        Cond(sSneak, sIdle, 0.15f, ("isWalking", false));
        Cond(sIdle, sCrouch, 0.12f, ("isCrouching", true));
        Cond(sWalk, sCrouch, 0.12f, ("isCrouching", true));
        Cond(sRun, sCrouch, 0.12f, ("isCrouching", true));
        Cond(sSneak, sCrouch, 0.12f, ("isCrouching", true));
        Cond(sCrouch, sIdle, 0.15f, ("isCrouching", false));

        foreach (AnimatorState grounded in new[] { sIdle, sWalk, sRun, sSneak, sCrouch })
        {
            AnimatorStateTransition toFall = grounded.AddTransition(sFall);
            Configure(toFall, false, 0.15f);
            toFall.AddCondition(AnimatorConditionMode.Greater, 0.25f, "AirTime");
        }

        AnimatorStateTransition jumpToFall = sJump.AddTransition(sFall);
        Configure(jumpToFall, true, 0.15f);
        jumpToFall.exitTime = 0.95f;

        AnimatorStateTransition fallToLand = sFall.AddTransition(sLand);
        Configure(fallToLand, false, 0.05f);
        fallToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        AnimatorStateTransition jumpToLand = sJump.AddTransition(sLand);
        Configure(jumpToLand, true, 0.05f);
        jumpToLand.exitTime = 0.6f;
        jumpToLand.AddCondition(AnimatorConditionMode.If, 0f, "isGrounded");

        foreach (AnimatorState oneShot in new[] { sLand, sAttack, sDash, sHurt, sInteract, sCollect })
        {
            AnimatorStateTransition back = oneShot.AddTransition(sIdle);
            Configure(back, true, 0.12f);
            back.exitTime = 1f;
        }

        AnyState(sm, sJump, "jumped", 0.05f);
        AnyState(sm, sAttack, "Attack", 0.05f);
        AnyState(sm, sDash, "Dash", 0.03f);
        AnyState(sm, sHurt, "Hurt", 0.05f);
        AnyState(sm, sInteract, "Interact", 0.1f);
        AnyState(sm, sCollect, "Collect", 0.1f);

        AnimatorStateTransition toDeath = sm.AddAnyStateTransition(sDeath);
        Configure(toDeath, false, 0.1f);
        toDeath.canTransitionToSelf = false;
        toDeath.AddCondition(AnimatorConditionMode.If, 0f, "isDead");

        AnimatorStateTransition revive = sDeath.AddTransition(sIdle);
        Configure(revive, false, 0.2f);
        revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");

        EditorUtility.SetDirty(controller);
        PlayerController = controller;
    }

    static void CreateLeverAnimations()
    {
        const string handle = "Lever";
        AnimationClip idleDown = SaveClip("Objects", "Lever_IdleDown", false, new[]
        {
            C(handle, RX, 0f, -35f, 0.1f, -35f), C(handle, RY, 0f, 0f, 0.1f, 0f), C(handle, RZ, 0f, 0f, 0.1f, 0f)
        });
        AnimationClip up = SaveClip("Objects", "Lever_Up", false, new[]
        {
            C(handle, RX, 0f, -35f, 0.2f, 45f, 0.3f, 35f), C(handle, RY, 0f, 0f, 0.3f, 0f), C(handle, RZ, 0f, 0f, 0.3f, 0f)
        });
        AnimationClip down = SaveClip("Objects", "Lever_Down", false, new[]
        {
            C(handle, RX, 0f, 35f, 0.2f, -45f, 0.3f, -35f), C(handle, RY, 0f, 0f, 0.3f, 0f), C(handle, RZ, 0f, 0f, 0.3f, 0f)
        });

        AnimatorController controller = NewController(AnimDir + "/Objects/LeverAnimator.controller");
        controller.AddParameter("LeverUp", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState sIdle = State(sm, "LeverIdle", idleDown, 250, 100);
        AnimatorState sUp = State(sm, "LeverUp", up, 500, 40);
        AnimatorState sDown = State(sm, "LeverDown", down, 500, 180);
        sm.defaultState = sIdle;
        Cond(sIdle, sUp, 0f, ("LeverUp", true));
        Cond(sDown, sUp, 0f, ("LeverUp", true));
        Cond(sUp, sDown, 0f, ("LeverUp", false));
        EditorUtility.SetDirty(controller);
        LeverController = controller;
    }

    static void CreateDoorAnimations()
    {
        const string panel = "DoorPanel";
        AnimationClip closed = SaveClip("Objects", "Door_Closed", false, new[]
        {
            C(panel, PY, 0f, 2.25f, 0.1f, 2.25f), C(panel, RX, 0f, 0f, 0.1f, 0f), C(panel, RY, 0f, 0f, 0.1f, 0f), C(panel, RZ, 0f, 0f, 0.1f, 0f)
        });
        AnimationClip open = SaveClip("Objects", "Door_Open", false, new[]
        {
            C(panel, PY, 0f, 2.25f, 0.15f, 2.25f, 1.2f, -2.3f),
            C(panel, RX, 0f, 0f, 1.2f, 0f), C(panel, RY, 0f, 0f, 1.2f, 0f),
            C(panel, RZ, 0f, 0f, 0.05f, 2f, 0.1f, -2f, 0.15f, 0f, 1.2f, 0f)
        });
        AnimationClip close = SaveClip("Objects", "Door_Close", false, new[]
        {
            C(panel, PY, 0f, -2.3f, 0.9f, 2.25f, 1f, 2.15f, 1.1f, 2.25f),
            C(panel, RX, 0f, 0f, 1.1f, 0f), C(panel, RY, 0f, 0f, 1.1f, 0f), C(panel, RZ, 0f, 0f, 1.1f, 0f)
        });

        AnimatorController controller = NewController(AnimDir + "/Objects/DoorAnimator.controller");
        controller.AddParameter("Open", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState sClosed = State(sm, "Closed", closed, 250, 100);
        AnimatorState sOpen = State(sm, "Opening", open, 500, 40);
        AnimatorState sClose = State(sm, "Closing", close, 500, 180);
        sm.defaultState = sClosed;
        Cond(sClosed, sOpen, 0f, ("Open", true));
        Cond(sClose, sOpen, 0.1f, ("Open", true));
        Cond(sOpen, sClose, 0.1f, ("Open", false));
        EditorUtility.SetDirty(controller);
        DoorController = controller;
    }

    static void CreateEnemyAnimations()
    {
        List<Curve> curves = new List<Curve>();
        foreach (string eye in new[] { "EyeL", "EyeR" })
        {
            float x = eye == "EyeL" ? -0.18f : 0.18f;
            curves.Add(C(eye, SY, 0f, 0.15f, 2.6f, 0.15f, 2.7f, 0.02f, 2.8f, 0.15f, 3f, 0.15f));
            curves.Add(C(eye, PX, 0f, x, 0.8f, x + 0.05f, 1.6f, x - 0.05f, 2.4f, x, 3f, x));
        }
        AnimationClip blink = SaveClip("Objects", "Enemy_Blink", true, curves);

        AnimatorController controller = NewController(AnimDir + "/Objects/EnemyAnimator.controller");
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        sm.defaultState = State(sm, "Blink", blink, 250, 100);
        EditorUtility.SetDirty(controller);
        EnemyController = controller;
    }

    static AnimatorController NewController(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
        return AnimatorController.CreateAnimatorControllerAtPath(path);
    }

    static AnimatorState State(AnimatorStateMachine sm, string name, Motion motion, float x, float y)
    {
        AnimatorState state = sm.AddState(name, new Vector3(x, y, 0f));
        state.motion = motion;
        return state;
    }

    static void Configure(AnimatorStateTransition transition, bool hasExitTime, float duration)
    {
        transition.hasExitTime = hasExitTime;
        transition.hasFixedDuration = true;
        transition.duration = duration;
    }

    static void Cond(AnimatorState from, AnimatorState to, float duration, params (string parameter, bool value)[] conditions)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        Configure(transition, false, duration);
        foreach ((string parameter, bool value) in conditions)
        {
            transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
        }
    }

    static void AnyState(AnimatorStateMachine sm, AnimatorState to, string trigger, float duration)
    {
        AnimatorStateTransition transition = sm.AddAnyStateTransition(to);
        Configure(transition, false, duration);
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, "isDead");
    }
}
