using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// FixedUpdate-only trajectory visualization for jumps, wall jumps, kunai throws, and dashes.
/// Zero-GC: preallocated arrays, LineRenderer.SetPositions, FixedUpdate render.
/// Works in Edit Mode (Gizmos) and Play Mode (Gizmos + LineRenderer).
/// </summary>
[RequireComponent(typeof(Movement))]
[RequireComponent(typeof(PlayerNinjutsu))]
[RequireComponent(typeof(MasterState))]
[RequireComponent(typeof(PlayerInputHandler))]
[ExecuteAlways]
public class TrajectoryPreview : MonoBehaviour
{
    // =====================================================================
    // REFS
    // =====================================================================
    private Movement _movement;
    private PlayerNinjutsu _ninjutsu;
    private MasterState _masterState;
    private PlayerInputHandler _playerInput;
    private Collider2D _playerCollider;
    private Rigidbody2D _playerRb;

    // =====================================================================
    // PREALLOCATED BUFFERS (Zero-GC)
    private TrajectorySimulator.SimResult _jumpResult = new();
    private TrajectorySimulator.SimResult _shortHopResult = new();
    private TrajectorySimulator.SimResult _wallJumpResult = new();
    private TrajectorySimulator.SimResult _kunaiResult = new();
    private TrajectorySimulator.SimResult _dashResult = new();
    // =====================================================================
    // SETTINGS
    // =====================================================================
    [Header("General")]
    [Tooltip("Show previews in Scene View (Gizmos/Handles).")]
    public bool showInSceneView = true;
    [Tooltip("Only show trajectory when player is selected in Scene/Hierarchy.")]
    public bool onlyWhenSelected = false;
    [Tooltip("Show previews in Game View (LineRenderer).")]
    public bool showInGameView = false;

    [Header("Jump Preview (Sasquatch / Dawnosaur Style)")]
    public bool showJumpArc = true;
    [Tooltip("Simulate jump moving forward at walk speed when stationary or in Edit Mode.")]
    public bool previewForwardMotion = true;
    public bool showShortHopArc = true;
    public bool shortHopDashed = true;
    [Tooltip("Show vertical height line to apex.")]
    public bool showHeightLine = true;

    [Header("Wall Jump Preview")]
    public bool showWallJumpArc = true;

    [Header("Kunai Preview")]
    public bool showKunaiArc = true;

    [Header("Dash Preview")]
    public bool showDashLine = true;

    [Header("Advanced Viz")]
    public bool showApexTick = true;
    public bool showCoyoteGhost = true;
    public bool showDeflectWindow = true;

    [Header("LineRenderer")]
    [Tooltip("Assign a LineRenderer for Game View (optional, auto-created).")]
    public LineRenderer lineRenderer;

    // =====================================================================
    // INTERNAL STATE
    // =====================================================================
    private Vector2 _lastWallNormal;

    // =====================================================================
    // UNITY LIFECYCLE
    // =====================================================================

    private void Awake()
    {
        EnsureRefs();

        // Link config from Resources
        if (TrajectorySimulator.Config == null)
            TrajectorySimulator.Config = Resources.Load<TrajectoryConfigSO>("TrajectoryConfig");

        if (showInGameView && lineRenderer == null)
            CreateLineRenderer();
    }

    private void OnEnable()
    {
        EnsureRefs();
        if (showInGameView && lineRenderer == null)
            CreateLineRenderer();
    }

    private void OnDisable()
    {
        if (lineRenderer != null)
            lineRenderer.enabled = false;
    }

    private void OnValidate()
    {
        EnsureRefs();

        if (showInGameView && lineRenderer == null)
            CreateLineRenderer();
        else if (!showInGameView && lineRenderer != null)
            lineRenderer.enabled = false;

        if (!Application.isPlaying && _movement != null)
        {
            float coyote = _movement.coyoteTime;
            SimulateAllEdit(1f, true, coyote);
        }
    }

    // =====================================================================
    // FIXEDUPDATE SIMULATION (Physics Authority)
    // =====================================================================

    private void FixedUpdate()
    {
        if (!Application.isPlaying) return;
        if (_movement == null || _masterState == null) return;

        bool canMove = _masterState.CanMove && _masterState.CurrentState == MasterStateType.Free;
        if (!canMove) return;

        SimulateAllFixed();
    }

    // =====================================================================
    // SIMULATION
    // =====================================================================

    private void SimulateAllFixed()
    {
        var cfg = TrajectorySimulator.Config;
        float moveInput = _playerInput?.Horizontal ?? 0f;
        bool holdJump = _playerInput?.JumpHeld ?? false;
        float coyoteRemaining = Mathf.Max(0f, _movement.CoyoteTimer);

        // --- Ground Jump / Short Hop ---
        if (showJumpArc && (_movement.IsGrounded || previewForwardMotion))
        {
            Vector2 origin = GetFeetPosition();
            float simInput = moveInput;
            if (previewForwardMotion && Mathf.Abs(simInput) < 0.05f)
                simInput = transform.localScale.x >= 0 ? 1f : -1f;

            Vector2 initialVel = new Vector2(simInput * _movement.walkSpeed, _movement.JumpVelocity);

            // Full jump
            TrajectorySimulator.SimulateJump(
                origin, initialVel, simInput, holdJump, false,
                coyoteRemaining, _movement.walkSpeed, _movement.airAcceleration,
                _movement.ground, _playerCollider, _movement.groundCheckDistance,
                ref _jumpResult, _movement.BaseGravityScale);

            // Short hop
            if (showShortHopArc)
            {
                TrajectorySimulator.SimulateShortHop(
                    origin, initialVel, simInput,
                    _movement.jumpCutVelocityMultiplier, _movement.jumpCutGravityMultiplier,
                    _movement.fallGravityMultiplier, _movement.maxFallSpeed,
                    _movement.walkSpeed, _movement.airAcceleration,
                    _movement.ground, _playerCollider, _movement.groundCheckDistance,
                    ref _shortHopResult, _movement.BaseGravityScale);
            }
        }
        else
        {
            _jumpResult.pointCount = 0;
            _shortHopResult.pointCount = 0;
        }

        // --- Wall Jump ---
        if (showWallJumpArc && _movement.IsWallSliding)
        {
            Vector2 origin = GetFeetPosition();
            _lastWallNormal = _movement.WallNormal;

            TrajectorySimulator.SimulateWallJump(
                origin, _movement.wallJumpForce, _lastWallNormal,
                moveInput, holdJump, coyoteRemaining,
                _movement.walkSpeed, _movement.airAcceleration,
                _movement.ground, _playerCollider, _movement.groundCheckDistance,
                ref _wallJumpResult, _movement.BaseGravityScale);
        }
        else
        {
            _wallJumpResult.pointCount = 0;
        }

        // --- Kunai Throw ---
        if (showKunaiArc && _ninjutsu != null && !_ninjutsu.HasActiveKunai && _ninjutsu.kunaiPrefab != null)
        {
            Vector2 origin = GetKunaiSpawnPosition();
            float direction = transform.localScale.x > 0 ? 1f : -1f;
            Vector2 forward = new Vector2(direction, 0f);
            Vector2 playerVel = _playerRb != null ? _playerRb.linearVelocity : Vector2.zero;

            Vector2 launchVel = _ninjutsu.CalculateKunaiLaunchVelocity(forward, playerVel);
            float gravityScale = _ninjutsu.KunaiGravityScale;

            TrajectorySimulator.SimulateProjectile(
                origin, launchVel, gravityScale, _ninjutsu.EffectiveKunaiBlockingLayers,
                ref _kunaiResult);
        }
        else
        {
            _kunaiResult.pointCount = 0;
        }

        // --- Dash ---
        if (showDashLine && _masterState != null)
        {
            Vector2 origin = GetFeetPosition();
            int direction = transform.localScale.x > 0 ? 1 : -1;

            TrajectorySimulator.SimulateDash(
                origin, direction, _masterState.dashSpeed, _masterState.dashSlideDuration,
                ref _dashResult);
        }
        else
        {
            _dashResult.pointCount = 0;
        }

        // Update LineRenderer in FixedUpdate (zero-lag)
        if (showInGameView && lineRenderer != null)
            UpdateLineRendererFixed();
    }

    // =====================================================================
    // GIZMOS & HANDLES (Scene View) — Edit Mode + Play Mode
    // =====================================================================

    private void OnDrawGizmos()
    {
        if (!onlyWhenSelected)
            RenderGizmosPass();
    }

    private void OnDrawGizmosSelected()
    {
        if (onlyWhenSelected)
            RenderGizmosPass();
    }

    private void RenderGizmosPass()
    {
        if (!showInSceneView) return;

        if (!Application.isPlaying)
        {
            EnsureRefs();
            if (TrajectorySimulator.Config == null)
                TrajectorySimulator.Config = Resources.Load<TrajectoryConfigSO>("TrajectoryConfig");

            float coyote = _movement != null ? _movement.coyoteTime : 0.12f;
            SimulateAllEdit(1f, true, coyote);
        }

        DrawAllGizmos();
    }

    private void SimulateAllEdit(float moveInput, bool holdJump, float coyoteRemaining)
    {
        if (_movement == null) return;

        // Ground Jump / Short Hop — Always live in Edit Mode!
        if (showJumpArc)
        {
            Vector2 origin = GetFeetPosition();
            float direction = transform.localScale.x >= 0 ? 1f : -1f;
            float simInput = previewForwardMotion ? direction : moveInput;
            Vector2 initialVel = new Vector2(simInput * _movement.walkSpeed, _movement.JumpVelocity);

            TrajectorySimulator.SimulateJump(
                origin, initialVel, simInput, holdJump, false,
                coyoteRemaining, _movement.walkSpeed, _movement.airAcceleration,
                _movement.ground, _playerCollider, _movement.groundCheckDistance,
                ref _jumpResult, _movement.BaseGravityScale);

            if (showShortHopArc)
            {
                TrajectorySimulator.SimulateShortHop(
                    origin, initialVel, simInput,
                    _movement.jumpCutVelocityMultiplier, _movement.jumpCutGravityMultiplier,
                    _movement.fallGravityMultiplier, _movement.maxFallSpeed,
                    _movement.walkSpeed, _movement.airAcceleration,
                    _movement.ground, _playerCollider, _movement.groundCheckDistance,
                    ref _shortHopResult, _movement.BaseGravityScale);
            }
        }
        else
        {
            _jumpResult.pointCount = 0;
            _shortHopResult.pointCount = 0;
        }

        // Wall Jump in Edit Mode
        if (showWallJumpArc)
        {
            Vector2 origin = GetFeetPosition();
            Vector2 normal = Vector2.left * (transform.localScale.x >= 0 ? 1f : -1f);
            TrajectorySimulator.SimulateWallJump(
                origin, _movement.wallJumpForce, normal,
                moveInput, holdJump, coyoteRemaining,
                _movement.walkSpeed, _movement.airAcceleration,
                _movement.ground, _playerCollider, _movement.groundCheckDistance,
                ref _wallJumpResult, _movement.BaseGravityScale);
        }
        else
        {
            _wallJumpResult.pointCount = 0;
        }

        // Kunai
        if (showKunaiArc && _ninjutsu != null && _ninjutsu.kunaiPrefab != null)
        {
            Vector2 origin = GetKunaiSpawnPosition();
            float direction = transform.localScale.x > 0 ? 1f : -1f;
            Vector2 forward = new Vector2(direction, 0f);

            Vector2 launchVel = _ninjutsu.CalculateKunaiLaunchVelocity(forward, Vector2.zero);
            float gravityScale = _ninjutsu.KunaiGravityScale;

            TrajectorySimulator.SimulateProjectile(
                origin, launchVel, gravityScale, _ninjutsu.EffectiveKunaiBlockingLayers,
                ref _kunaiResult);
        }
        else
        {
            _kunaiResult.pointCount = 0;
        }

        // Dash
        if (showDashLine && _masterState != null)
        {
            Vector2 origin = GetFeetPosition();
            int direction = transform.localScale.x > 0 ? 1 : -1;

            TrajectorySimulator.SimulateDash(
                origin, direction, _masterState.dashSpeed, _masterState.dashSlideDuration,
                ref _dashResult);
        }
        else
        {
            _dashResult.pointCount = 0;
        }
    }

    private void DrawAllGizmos()
    {
        var cfg = TrajectorySimulator.Config;
        float lineWidth = cfg != null ? cfg.gizmoLineWidth : 3.5f;

        // Full Jump Arc
        if (showJumpArc && _jumpResult.pointCount > 1)
        {
            Color arcColor = cfg?.jumpArcColor ?? Color.white;
            DrawLineUniversal(_jumpResult.points, _jumpResult.pointCount, arcColor, lineWidth);

            Vector2 landingPos = _jumpResult.hitGround ? _jumpResult.impactPoint : _jumpResult.points[_jumpResult.pointCount - 1];
            DrawImpactMarker(landingPos, cfg?.impactColor ?? new Color(0.2f, 1f, 0.4f, 0.9f));

            // Apex tick and height line
            if (showApexTick && _jumpResult.apexIndex >= 0 && _jumpResult.apexIndex < _jumpResult.pointCount)
            {
                Vector2 apexPoint = _jumpResult.points[_jumpResult.apexIndex];
                Color apexColor = cfg?.apexMarkerColor ?? new Color(1f, 0.85f, 0.2f, 1f);
                DrawApexTick(apexPoint, apexColor);

                if (showHeightLine)
                {
                    Vector2 feet = GetFeetPosition();
                    Gizmos.color = new Color(apexColor.r, apexColor.g, apexColor.b, 0.35f);
                    Gizmos.DrawLine(new Vector2(apexPoint.x, feet.y), apexPoint);
                }
            }

            // Coyote ghost
            if (showCoyoteGhost && _movement != null && _movement.CoyoteTimer > 0f && !_movement.IsGrounded)
                DrawCoyoteGhost(_jumpResult, cfg?.coyoteGhostColor ?? new Color(0, 1, 1, 0.2f));
        }

        // Short Hop (dashed)
        if (showShortHopArc && _shortHopResult.pointCount > 1)
        {
            Color shortHopColor = cfg?.shortHopArcColor ?? new Color(1f, 1f, 1f, 0.45f);
            if (shortHopDashed)
                DrawGizmoDashedLine(_shortHopResult.points, _shortHopResult.pointCount, shortHopColor);
            else
                DrawLineUniversal(_shortHopResult.points, _shortHopResult.pointCount, shortHopColor, lineWidth * 0.7f);

            if (_shortHopResult.hitGround)
                DrawImpactMarker(_shortHopResult.impactPoint, cfg?.impactColor ?? Color.green);
        }

        // Wall Jump
        if (showWallJumpArc && _wallJumpResult.pointCount > 1)
        {
            Color wallJumpColor = cfg?.wallJumpArcColor ?? Color.magenta;
            DrawLineUniversal(_wallJumpResult.points, _wallJumpResult.pointCount, wallJumpColor, lineWidth);

            if (_wallJumpResult.hitGround)
                DrawImpactMarker(_wallJumpResult.impactPoint, wallJumpColor);

            if (showApexTick && _wallJumpResult.apexIndex >= 0 && _wallJumpResult.apexIndex < _wallJumpResult.pointCount)
                DrawApexTick(_wallJumpResult.points[_wallJumpResult.apexIndex], wallJumpColor);
        }

        // Kunai
        if (showKunaiArc && _kunaiResult.pointCount > 1)
        {
            Color kunaiColor = cfg?.kunaiArcColor ?? Color.yellow;
            DrawLineUniversal(_kunaiResult.points, _kunaiResult.pointCount, kunaiColor, lineWidth);

            if (_kunaiResult.hitWall)
                DrawImpactMarker(_kunaiResult.impactPoint, new Color(1, 0.5f, 0, 1f));
        }

        // Dash
        if (showDashLine && _dashResult.pointCount > 1)
        {
            Color dashColor = cfg?.dashLineColor ?? Color.white;
            DrawLineUniversal(_dashResult.points, _dashResult.pointCount, dashColor, lineWidth);
        }

        // Deflect window zone (if player is guarding)
        if (showDeflectWindow && _playerInput?.GuardHeld == true && _movement?.IsGrounded == true)
            DrawDeflectWindow(cfg?.deflectWindowColor ?? new Color(1, 0.5f, 0, 0.3f));
    }

    // =====================================================================
    // HELPERS
    // =====================================================================

    private void EnsureRefs()
    {
        if (_movement == null) _movement = GetComponent<Movement>();
        if (_ninjutsu == null) _ninjutsu = GetComponent<PlayerNinjutsu>();
        if (_masterState == null) _masterState = GetComponent<MasterState>();
        if (_playerInput == null) _playerInput = GetComponent<PlayerInputHandler>();
        if (_playerCollider == null) _playerCollider = GetComponent<Collider2D>();
        if (_playerRb == null) _playerRb = GetComponent<Rigidbody2D>();
    }

    private Vector2 GetFeetPosition()
    {
        if (_movement != null && _movement.legs != null)
            return _movement.legs.position;
        if (_playerCollider != null)
            return new Vector2(transform.position.x, _playerCollider.bounds.min.y);
        return transform.position;
    }

    private Vector2 GetKunaiSpawnPosition()
    {
        if (_ninjutsu != null)
            return _ninjutsu.GetKunaiSpawnPosition();
        return (Vector2)transform.position + new Vector2(0f, 0.85f);
    }

    // =====================================================================
    // GIZMO & HANDLES DRAWING
    // =====================================================================

    private void DrawLineUniversal(Vector2[] points, int count, Color color, float thickness)
    {
        if (count < 2) return;
#if UNITY_EDITOR
        UnityEditor.Handles.color = color;
        Vector3[] v3 = new Vector3[count];
        for (int i = 0; i < count; i++)
            v3[i] = new Vector3(points[i].x, points[i].y, 0f);
        UnityEditor.Handles.DrawAAPolyLine(thickness, v3);
#else
        Gizmos.color = color;
        for (int i = 1; i < count; i++)
            Gizmos.DrawLine(points[i - 1], points[i]);
#endif
    }

    private void DrawGizmoDashedLine(Vector2[] points, int count, Color color)
    {
        const float dashLength = 0.15f;
        const float gapLength = 0.1f;
        Gizmos.color = color;

        for (int i = 1; i < count; i++)
        {
            Vector2 start = points[i - 1];
            Vector2 end = points[i];
            Vector2 dir = (end - start).normalized;
            float dist = Vector2.Distance(start, end);
            float traveled = 0f;
            bool draw = true;

            while (traveled < dist)
            {
                float segment = draw ? dashLength : gapLength;
                float nextTravel = Mathf.Min(traveled + segment, dist);
                Vector2 p1 = start + dir * traveled;
                Vector2 p2 = start + dir * nextTravel;

                if (draw)
                    Gizmos.DrawLine(p1, p2);

                traveled = nextTravel;
                draw = !draw;
            }
        }
    }

    private void DrawImpactMarker(Vector2 pos, Color color)
    {
#if UNITY_EDITOR
        UnityEditor.Handles.color = color;
        UnityEditor.Handles.DrawWireDisc(pos, Vector3.forward, 0.2f);
#endif
        Gizmos.color = color;
        float s = 0.18f;
        Gizmos.DrawLine(pos + Vector2.left * s, pos + Vector2.right * s);
        Gizmos.DrawLine(pos + Vector2.up * s, pos + Vector2.down * s);
    }

    private void DrawApexTick(Vector2 pos, Color color)
    {
#if UNITY_EDITOR
        UnityEditor.Handles.color = color;
        UnityEditor.Handles.DrawSolidDisc(pos, Vector3.forward, 0.05f);
#endif
        Gizmos.color = color;
        float w = 0.4f;
        Gizmos.DrawLine(pos + Vector2.left * w, pos + Vector2.right * w);
    }

    private void DrawCoyoteGhost(TrajectorySimulator.SimResult result, Color color)
    {
        if (result.pointCount < 2) return;

        // Find coyote expiration tick
        var cfg = TrajectorySimulator.Config;
        float coyoteTime = cfg?.coyoteTime ?? 0.1f;
        float dt = Time.fixedDeltaTime;
        int coyoteTick = Mathf.Min(Mathf.CeilToInt(coyoteTime / dt), result.pointCount - 1);

        Gizmos.color = color;
        for (int i = coyoteTick; i < result.pointCount - 1; i++)
        {
            Gizmos.DrawLine(result.points[i], result.points[i + 1]);
        }
    }

    private void DrawDeflectWindow(Color color)
    {
        Gizmos.color = color;
        Vector2 center = GetFeetPosition();
        float radius = 1.5f;
        int segments = 16;
        for (int i = 0; i < segments; i++)
        {
            float a1 = (i / (float)segments) * Mathf.PI * 2f;
            float a2 = ((i + 1) / (float)segments) * Mathf.PI * 2f;
            Gizmos.DrawLine(center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius,
                            center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * radius);
        }
    }

    // =====================================================================
    // LINERENDERER (Game View) — FixedUpdate
    // =====================================================================

    private void CreateLineRenderer()
    {
        if (lineRenderer != null) return;

        var go = new GameObject("TrajectoryLine");
        go.transform.SetParent(transform);
        go.transform.localPosition = Vector3.zero;
        lineRenderer = go.AddComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.loop = false;

        var cfg = TrajectorySimulator.Config;
        if (cfg != null)
        {
            lineRenderer.startWidth = lineRenderer.endWidth = cfg.lineWidth * 0.02f;
            if (cfg.lineMaterial != null)
                lineRenderer.material = cfg.lineMaterial;
        }
        else
        {
            lineRenderer.startWidth = lineRenderer.endWidth = 0.04f;
            lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
        }
        lineRenderer.sortingOrder = 100;
        lineRenderer.enabled = false;
    }

    private void UpdateLineRendererFixed()
    {
        if (lineRenderer == null) return;

        // Combine all visible arcs into one LineRenderer
        var allPoints = new List<Vector2>();

        if (showJumpArc && _jumpResult.pointCount > 1)
            for (int i = 0; i < _jumpResult.pointCount; i++) allPoints.Add(_jumpResult.points[i]);

        if (showShortHopArc && _shortHopResult.pointCount > 1)
            for (int i = 0; i < _shortHopResult.pointCount; i++) allPoints.Add(_shortHopResult.points[i]);

        if (showWallJumpArc && _wallJumpResult.pointCount > 1)
            for (int i = 0; i < _wallJumpResult.pointCount; i++) allPoints.Add(_wallJumpResult.points[i]);

        if (showKunaiArc && _kunaiResult.pointCount > 1)
            for (int i = 0; i < _kunaiResult.pointCount; i++) allPoints.Add(_kunaiResult.points[i]);

        if (showDashLine && _dashResult.pointCount > 1)
            for (int i = 0; i < _dashResult.pointCount; i++) allPoints.Add(_dashResult.points[i]);

        if (allPoints.Count > 1)
        {
            lineRenderer.enabled = true;
            lineRenderer.positionCount = allPoints.Count;
            for (int i = 0; i < allPoints.Count; i++)
                lineRenderer.SetPosition(i, new Vector3(allPoints[i].x, allPoints[i].y, 0f));
        }
        else
        {
            lineRenderer.enabled = false;
        }
    }
}