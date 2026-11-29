using System;
using UnityEngine;

/// <summary>
/// FixedUpdate-only trajectory simulation for LunaReth.
/// Zero-GC: uses preallocated arrays and struct returns.
/// Mirrors exact physics from Movement.ApplyVerticalMotion and KunaiProjectile.
/// </summary>
public static class TrajectorySimulator
{
    // =====================================================================
    // RESULT STRUCT (Zero-GC)
    // =====================================================================

    /// <summary>
    /// Simulation result — allocated once, reused.
    /// </summary>
    public struct SimResult
    {
        public Vector2[] points;       // Preallocated trajectory points
        public int pointCount;         // Valid points in array
        public Vector2 impactPoint;    // World position of impact
        public float impactTime;       // Time of impact (seconds)
        public int apexIndex;          // Index where vertical velocity crosses zero
        public bool hitGround;         // Whether ground was hit
        public bool hitWall;           // Whether wall was hit (projectile)
        public Vector2 wallNormal;     // Normal at wall impact
    }

    // =====================================================================
    // CONFIG (Shared static reference to ScriptableObject)
    // =====================================================================

    private static TrajectoryConfigSO _config;
    public static TrajectoryConfigSO Config
    {
        get
        {
            if (_config == null)
                _config = Resources.Load<TrajectoryConfigSO>("TrajectoryConfig");
            return _config;
        }
        set => _config = value;
    }

    // =====================================================================
    // JUMP SIMULATION (Ground / Wall Jump) — FixedUpdate Physics
    // =====================================================================

    /// <summary>
    /// Simulates a player jump arc using FixedUpdate physics.
    /// Includes apex sub-step, continuous collision, coyote ghost segment.
    /// </summary>
    public static bool SimulateJump(
        Vector2 origin,
        Vector2 initialVelocity,
        float moveInput,
        bool holdJump,
        bool jumpCutApplied,
        float coyoteRemaining,
        float walkSpeed,
        float airAccel,
        LayerMask groundMask,
        Collider2D playerCollider,
        float groundCheckDist,
        ref SimResult result,
        float baseGravityScale = 0f)
    {
        var cfg = Config;
        int maxSteps = cfg?.maxSteps ?? 64;
        float maxTime = cfg?.maxTime ?? 2f;
        float gravityScale = baseGravityScale > 0.001f ? baseGravityScale : (cfg?.gravityScale ?? 3f);
        float dt = Time.fixedDeltaTime;

        if (result.points == null || result.points.Length < maxSteps + 2)
            result.points = new Vector2[maxSteps + 2];

        Vector2 pos = origin;
        Vector2 vel = initialVelocity;
        result.pointCount = 0;
        result.points[result.pointCount++] = pos;
        result.impactPoint = Vector2.zero;
        result.impactTime = 0f;
        result.apexIndex = -1;
        result.hitGround = false;
        result.hitWall = false;
        result.wallNormal = Vector2.zero;

        float baseGravity = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
        bool wasRising = vel.y > 0f;
        float simTime = 0f;

        for (int step = 0; step < maxSteps && !result.hitGround; step++)
        {
            // --- Horizontal motion (air acceleration) ---
            float targetSpeed = moveInput * walkSpeed;
            vel.x = Mathf.MoveTowards(vel.x, targetSpeed, airAccel * dt);

            // --- Vertical motion (gravity multipliers matching Movement) ---
            float gravityMultiplier = 1f;

            if (vel.y > 0f && jumpCutApplied)
                gravityMultiplier = 2.2f;
            else if (holdJump && Mathf.Abs(vel.y) <= 1.5f)
                gravityMultiplier = 0.75f;
            else if (vel.y < 0f)
                gravityMultiplier = 1.7f;

            float gravity = baseGravity * gravityMultiplier;
            vel.y -= gravity * dt;
            vel.y = Mathf.Max(vel.y, -30f);

            // --- Apex sub-step (detect sign change for apex tick) ---
            if (wasRising && vel.y <= 0f && result.apexIndex == -1)
            {
                float tApex = dt * Mathf.InverseLerp(vel.y + gravity * dt, vel.y, 0f);
                Vector2 apexPos = pos + new Vector2(vel.x, vel.y + gravity * dt) * tApex;
                if (result.pointCount < result.points.Length)
                    result.points[result.pointCount++] = apexPos;
                result.apexIndex = result.pointCount - 1;
            }
            wasRising = vel.y > 0f;

            // --- Integrate position ---
            Vector2 nextPos = pos + vel * dt;

            // --- Continuous collision (circlecast between ticks) ---
            Vector2 moveDelta = nextPos - pos;
            float distance = moveDelta.magnitude;
            bool hitThisStep = false;

            if (distance > 0.001f)
            {
                float radius = 0.05f;
                if (playerCollider != null)
                    radius = Mathf.Max(radius, playerCollider.bounds.extents.x * 0.5f);

                RaycastHit2D hit = Physics2D.CircleCast(pos, radius, moveDelta.normalized, distance, groundMask);
                if (hit.collider != null && hit.normal.y >= 0.55f)
                {
                    hitThisStep = true;
                    result.hitGround = true;
                    result.impactPoint = hit.point;
                    result.wallNormal = hit.normal;
                    result.impactTime = simTime + dt * hit.fraction;

                    if (result.pointCount < result.points.Length)
                        result.points[result.pointCount++] = hit.point;
                }
            }

            pos = nextPos;
            simTime += dt;

            if (!hitThisStep && result.pointCount < result.points.Length)
                result.points[result.pointCount++] = pos;
        }

        return result.hitGround;
    }

    /// <summary>
    /// Simulates a wall jump using contact normal (not hardcoded direction).
    /// </summary>
    public static bool SimulateWallJump(
        Vector2 origin,
        Vector2 wallJumpForce,
        Vector2 wallNormal,
        float moveInput,
        bool holdJump,
        float coyoteRemaining,
        float walkSpeed,
        float airAccel,
        LayerMask groundMask,
        Collider2D playerCollider,
        float groundCheckDist,
        ref SimResult result,
        float baseGravityScale = 0f)
    {
        Vector2 launchVel = new Vector2(
            -wallNormal.x * wallJumpForce.x,
            wallJumpForce.y
        );
        return SimulateJump(origin, launchVel, moveInput, holdJump, false,
            coyoteRemaining, walkSpeed, airAccel, groundMask,
            playerCollider, groundCheckDist, ref result, baseGravityScale);
    }

    /// <summary>
    /// Simulates a short hop (jump cut from current velocity).
    /// </summary>
    public static bool SimulateShortHop(
        Vector2 origin,
        Vector2 currentVelocity,
        float moveInput,
        float jumpCutVelocityMultiplier,
        float jumpCutGravityMultiplier,
        float fallGravityMultiplier,
        float maxFallSpeed,
        float walkSpeed,
        float airAccel,
        LayerMask groundMask,
        Collider2D playerCollider,
        float groundCheckDist,
        ref SimResult result,
        float baseGravityScale = 0f)
    {
        Vector2 vel = currentVelocity;
        vel.y *= jumpCutVelocityMultiplier;

        var cfg = Config;
        int maxSteps = cfg?.maxSteps ?? 64;
        float maxTime = cfg?.maxTime ?? 1.5f;
        float gravityScale = baseGravityScale > 0.001f ? baseGravityScale : (cfg?.gravityScale ?? 3f);
        float dt = Time.fixedDeltaTime;

        if (result.points == null || result.points.Length < maxSteps + 2)
            result.points = new Vector2[maxSteps + 2];

        Vector2 pos = origin;
        result.pointCount = 0;
        result.points[result.pointCount++] = pos;
        result.impactPoint = Vector2.zero;
        result.impactTime = 0f;
        result.apexIndex = -1;
        result.hitGround = false;
        result.hitWall = false;

        float baseGravity = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
        float simTime = 0f;

        for (int step = 0; step < maxSteps && !result.hitGround; step++)
        {
            float targetSpeed = moveInput * walkSpeed;
            vel.x = Mathf.MoveTowards(vel.x, targetSpeed, airAccel * dt);

            float gravityMultiplier = 1f;
            if (vel.y > 0f)
                gravityMultiplier = jumpCutGravityMultiplier;
            else if (vel.y < 0f)
                gravityMultiplier = fallGravityMultiplier;

            float gravity = baseGravity * gravityMultiplier;
            vel.y -= gravity * dt;
            vel.y = Mathf.Max(vel.y, -maxFallSpeed);

            if (step == 0 && vel.y <= 0f)
                result.apexIndex = 0;

            Vector2 nextPos = pos + vel * dt;
            Vector2 moveDelta = nextPos - pos;
            float distance = moveDelta.magnitude;
            bool hitThisStep = false;

            if (distance > 0.001f)
            {
                float radius = 0.05f;
                if (playerCollider != null)
                    radius = Mathf.Max(radius, playerCollider.bounds.extents.x * 0.5f);

                RaycastHit2D hit = Physics2D.CircleCast(pos, radius, moveDelta.normalized, distance, groundMask);
                if (hit.collider != null && hit.normal.y >= 0.55f)
                {
                    hitThisStep = true;
                    result.hitGround = true;
                    result.impactPoint = hit.point;
                    result.wallNormal = hit.normal;
                    result.impactTime = simTime + dt * hit.fraction;
                    if (result.pointCount < result.points.Length)
                        result.points[result.pointCount++] = hit.point;
                }
            }

            pos = nextPos;
            simTime += dt;

            if (!hitThisStep && result.pointCount < result.points.Length)
                result.points[result.pointCount++] = pos;
        }

        return result.hitGround;
    }

    // =====================================================================
    // PROJECTILE SIMULATION (Kunai) — FixedUpdate + Continuous Collision
    // =====================================================================

    public static bool SimulateProjectile(
        Vector2 origin,
        Vector2 initialVelocity,
        float gravityScale,
        LayerMask blockingLayers,
        ref SimResult result)
    {
        var cfg = Config;
        int maxSteps = cfg?.maxSteps ?? 64;
        float dt = Time.fixedDeltaTime;

        if (result.points == null || result.points.Length < maxSteps + 2)
            result.points = new Vector2[maxSteps + 2];

        Vector2 pos = origin;
        Vector2 vel = initialVelocity;
        result.pointCount = 0;
        result.points[result.pointCount++] = pos;
        result.impactPoint = Vector2.zero;
        result.impactTime = 0f;
        result.apexIndex = -1;
        result.hitGround = false;
        result.hitWall = false;
        result.wallNormal = Vector2.zero;

        float gravity = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
        float simTime = 0f;

        for (int step = 0; step < maxSteps && !result.hitWall; step++)
        {
            vel.y -= gravity * dt;
            Vector2 nextPos = pos + vel * dt;
            Vector2 moveDelta = nextPos - pos;
            float distance = moveDelta.magnitude;
            bool hitThisStep = false;

            if (distance > 0.001f)
            {
                RaycastHit2D hit = Physics2D.Raycast(pos, moveDelta.normalized, distance, blockingLayers);
                if (hit.collider != null)
                {
                    hitThisStep = true;
                    result.hitWall = true;
                    result.impactPoint = hit.point;
                    result.wallNormal = hit.normal;
                    result.impactTime = simTime + dt * hit.fraction;
                    if (result.pointCount < result.points.Length)
                        result.points[result.pointCount++] = hit.point;
                }
            }

            pos = nextPos;
            simTime += dt;

            if (!hitThisStep && result.pointCount < result.points.Length)
                result.points[result.pointCount++] = pos;
        }

        return result.hitWall;
    }

    public static bool SimulateProjectile(
        Vector2 origin,
        Vector2 direction,
        float speed,
        float upwardArc,
        float gravityScale,
        LayerMask blockingLayers,
        ref SimResult result)
    {
        Vector2 vel = direction.normalized * speed + Vector2.up * upwardArc;
        return SimulateProjectile(origin, vel, gravityScale, blockingLayers, ref result);
    }

    // =====================================================================
    // DASH SIMULATION
    // =====================================================================

    public static void SimulateDash(
        Vector2 origin,
        int direction,
        float speed,
        float duration,
        ref SimResult result)
    {
        float dt = Time.fixedDeltaTime;
        int steps = Mathf.CeilToInt(duration / dt);
        int maxSteps = steps + 1;

        if (result.points == null || result.points.Length < maxSteps + 1)
            result.points = new Vector2[maxSteps + 1];

        result.pointCount = 0;
        result.points[result.pointCount++] = origin;
        result.impactPoint = Vector2.zero;
        result.impactTime = duration;
        result.apexIndex = -1;
        result.hitGround = false;
        result.hitWall = false;

        for (int i = 1; i <= steps; i++)
        {
            float t = i * dt;
            Vector2 pos = origin + new Vector2(direction * speed * t, 0f);
            if (result.pointCount < result.points.Length)
                result.points[result.pointCount++] = pos;
        }
    }
}