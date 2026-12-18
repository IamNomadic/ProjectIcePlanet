using UnityEngine;
using UnityEngine.AI;

// Both states navigate from the physical body. Only chasing may leave the mesh to descend.
public sealed class EnemyNavigation
{
    private readonly StateMachineContext ctx;
    private readonly HoverController hover;
    private readonly NavMeshPath path = new NavMeshPath();
    private readonly float acceleration;
    private readonly float turnSpeed;
    private string lastWarning;
    private readonly float stoppingDistance;
    private Vector3 chaseGround;
    private bool pursuingDescent;
    public bool IsDescending { get; private set; }

    public EnemyNavigation(StateMachineContext context, float speed, float stoppingDistance,
        float movementAcceleration, float rotationSpeed)
    {
        ctx = context;
        hover = ctx.transform.GetComponent<HoverController>();
        acceleration = Mathf.Max(0.1f, movementAcceleration);
        turnSpeed = Mathf.Max(0f, rotationSpeed);
        this.stoppingDistance = Mathf.Max(0f, stoppingDistance);
        if (ctx.agent == null || ctx.rb3D == null || hover == null)
        {
            Warn("Enemy navigation requires a NavMeshAgent, Rigidbody and HoverController on the same object.");
            return;
        }

        var agent = ctx.agent;
        agent.updatePosition = false;
        agent.updateRotation = false;
        agent.speed = Mathf.Max(0f, speed);
        agent.acceleration = acceleration;
        agent.stoppingDistance = Mathf.Max(0f, stoppingDistance);
        agent.autoBraking = true;
        agent.autoTraverseOffMeshLink = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        agent.radius = hover.BodyRadius;
        agent.height = hover.NavigationHeight;
        agent.baseOffset = 0f;
        // These enemies have no jump/link traversal motor.
        int jumpArea = NavMesh.GetAreaFromName("Jump");
        if (jumpArea >= 0)
            agent.areaMask &= ~(1 << jumpArea);
        Synchronize();
    }

    private NavMeshQueryFilter Filter => new NavMeshQueryFilter
    {
        agentTypeID = ctx.agent.agentTypeID,
        areaMask = ctx.agent.areaMask
    };

    public bool Synchronize()
    {
        if (ctx.agent == null || !ctx.agent.isActiveAndEnabled || ctx.rb3D == null || hover == null)
            return false;

        Vector3 position = ctx.rb3D.position;
        if (!hover.TryGetGroundBelow(position, hover.BodyHeight + 2f, out RaycastHit ground) ||
            !hover.IsWalkable(ground.normal) ||
            !TrySampleGround(ground.point, out NavMeshHit hit))
        {
            Stop();
            Warn("Enemy is not above walkable NavMesh. Check spawn placement and rebuild navigation.");
            return false;
        }

        var agent = ctx.agent;
        if (!agent.isOnNavMesh || (agent.nextPosition - hit.position).sqrMagnitude > 1f)
        {
            bool placed = agent.Warp(hit.position);
            ctx.transform.position = position;
            ctx.rb3D.position = position;
            if (!placed)
            {
                Warn("Enemy could not bind to its NavMesh agent type.");
                return false;
            }
        }

        agent.nextPosition = hit.position;
        return true;
    }

    private bool TrySampleGround(Vector3 ground, out NavMeshHit hit)
    {
        // Voxelized slopes have a small height error; allow that without a wide floor search.
        if (!NavMesh.SamplePosition(ground, out hit, 0.5f, Filter)) return false;
        Vector3 offset = hit.position - ground;
        return Mathf.Abs(offset.y) <= 0.35f && offset.x * offset.x + offset.z * offset.z <= 0.0625f;
    }

    public bool TrySetDestination(Vector3 position, float groundSearchDistance)
    {
        pursuingDescent = false;
        if (!Synchronize()) return false;
        if (!hover.TryGetGroundBelow(position + Vector3.up * 0.1f,
                Mathf.Max(0.1f, groundSearchDistance), out RaycastHit ground) ||
            !hover.IsWalkable(ground.normal) ||
            !TrySampleGround(ground.point, out NavMeshHit goal))
        {
            Stop();
            Warn("Enemy destination has no walkable ground/NavMesh directly below it.");
            return false;
        }

        if (!ctx.agent.CalculatePath(goal.position, path) || path.status != NavMeshPathStatus.PathComplete ||
            !ctx.agent.SetPath(path))
        {
            Stop();
            Warn("Enemy destination is unreachable; refusing a partial path.");
            return false;
        }

        ctx.agent.isStopped = false;
        ctx.agent.stoppingDistance = stoppingDistance;
        lastWarning = null;
        return true;
    }

    public bool TrySetChaseDestination(Vector3 position, float groundSearchDistance)
    {
        if (hover == null || ctx.rb3D == null || ctx.agent == null) return false;
        if (!hover.TryGetGroundBelow(position + Vector3.up * 0.1f,
                Mathf.Max(0.1f, groundSearchDistance), out RaycastHit targetGround))
        {
            Stop();
            Warn("Chase target has no ground below it within the ground-search distance.");
            return false;
        }

        chaseGround = targetGround.point;
        if (IsDescending) return true;
        if (!Synchronize()) return false;

        bool sampled = TrySampleGround(chaseGround, out NavMeshHit goal);
        if (sampled && ctx.agent.CalculatePath(goal.position, path) &&
            path.status == NavMeshPathStatus.PathComplete && ctx.agent.SetPath(path))
        {
            pursuingDescent = false;
            ctx.agent.stoppingDistance = stoppingDistance;
            ctx.agent.isStopped = false;
            lastWarning = null;
            return true;
        }

        // A chase may reach the edge of its current island, then descend under physics.
        // Wandering still requires a complete walkable path.
        if (chaseGround.y < hover.FeetY - 0.4f)
        {
            bool hasRoute = sampled && ctx.agent.CalculatePath(goal.position, path) &&
                path.status != NavMeshPathStatus.PathInvalid;
            if (!hasRoute && NavMesh.Raycast(ctx.agent.nextPosition, chaseGround, out NavMeshHit edge, Filter))
                hasRoute = ctx.agent.CalculatePath(edge.position, path) &&
                    path.status != NavMeshPathStatus.PathInvalid;
            if (hasRoute && ctx.agent.SetPath(path))
            {
                pursuingDescent = true;
                ctx.agent.stoppingDistance = 0f;
                ctx.agent.isStopped = false;
                lastWarning = null;
                return true;
            }
        }

        Stop();
        Warn("Chase target cannot be reached by walking or descending.");
        return false;
    }

    public void FixedExecute()
    {
        if (IsDescending)
        {
            if (hover.IsGrounded && TrySampleGround(
                    new Vector3(ctx.rb3D.position.x, hover.FeetY, ctx.rb3D.position.z), out _))
            {
                IsDescending = false;
                if (Synchronize())
                    TrySetChaseDestination(chaseGround + Vector3.up * 0.1f, 1f);
            }
            else
            {
                MoveDownhill();
                return;
            }
        }
        if (!Synchronize()) return;
        var agent = ctx.agent;
        var rb = ctx.rb3D;
        if (pursuingDescent && TryStartDescent()) return;
        if (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete && !pursuingDescent)
        {
            Stop();
            Warn("Enemy route became incomplete; stopping until a complete path is available.");
            return;
        }
        if (!hover.IsGrounded)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        Vector3 desired = agent.hasPath && !agent.pathPending && !agent.isStopped
            ? agent.desiredVelocity
            : Vector3.zero;
        desired.y = 0f;
        float remaining = agent.hasPath ? Mathf.Max(0f, agent.remainingDistance - agent.stoppingDistance) : 0f;
        desired = Vector3.ClampMagnitude(desired, Mathf.Sqrt(2f * acceleration * remaining));
        Vector3 planar = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        planar = Vector3.MoveTowards(planar, desired, acceleration * Time.fixedDeltaTime);

        Vector3 ground = new Vector3(rb.position.x, hover.FeetY, rb.position.z);
        Vector3 step = planar * Time.fixedDeltaTime;
        if (step.sqrMagnitude > 0.000001f &&
            NavMesh.Raycast(agent.nextPosition, agent.nextPosition + step, out NavMeshHit edge, Filter))
        {
            // Braking can carry velocity into a corner even when steering already points around it.
            planar = Vector3.ProjectOnPlane(planar, edge.normal);
            planar.y = 0f;
            step = planar * Time.fixedDeltaTime;
            if (NavMesh.Raycast(agent.nextPosition, agent.nextPosition + step, out _, Filter))
                planar = Vector3.zero;
        }
        step = planar * Time.fixedDeltaTime;
        float reach = NavMesh.GetSettingsByID(agent.agentTypeID).agentClimb +
                      step.magnitude * Mathf.Tan(hover.SlopeLimitDegrees * Mathf.Deg2Rad) + 0.1f;
        if (step.sqrMagnitude > 0.000001f &&
            (!hover.TryGetGroundBelow(ground + step + Vector3.up * reach, reach * 2f, out RaycastHit ahead) ||
             !hover.IsWalkable(ahead.normal)))
        {
            planar = Vector3.zero;
        }

        Vector3 normal = hover.GroundNormal;
        Vector3 tangent = Vector3.ProjectOnPlane(planar, normal);
        // Preserve suspension motion instead of braking the spring's vertical velocity every physics tick.
        float slopeVelocity = normal.y > 0.01f
            ? -(normal.x * planar.x + normal.z * planar.z) / normal.y
            : 0f;
        rb.linearVelocity = new Vector3(planar.x, slopeVelocity +
                                                  Vector3.Dot(rb.linearVelocity, normal) * normal.y, planar.z);
        if (tangent.sqrMagnitude > 0.01f)
        {
            Vector3 forward = new Vector3(planar.x, 0f, planar.z);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(forward),
                1f - Mathf.Exp(-turnSpeed * Time.fixedDeltaTime)));
        }
    }

    private bool TryStartDescent()
    {
        var agent = ctx.agent;
        if (agent.hasPath && agent.remainingDistance > hover.BodyRadius * 3f) return false;
        Vector3 direction = chaseGround - ctx.rb3D.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f || chaseGround.y >= hover.FeetY - 0.4f) return false;
        direction.Normalize();

        Vector3 probe = new Vector3(ctx.rb3D.position.x, hover.FeetY + 0.2f, ctx.rb3D.position.z) +
            direction * (hover.BodyRadius * 2f + 0.25f);
        float depth = hover.FeetY - chaseGround.y + 2f;
        if (!hover.TryGetGroundBelow(probe, depth, out RaycastHit landing) ||
            landing.point.y >= hover.FeetY - 0.1f ||
            Vector3.Dot(landing.normal, direction) < -0.05f)
            return false;

        // A wall or overhang in front is not a downhill exit.
        if (Physics.SphereCast(ctx.rb3D.position, hover.BodyRadius * 0.9f, direction,
                out _, hover.BodyRadius * 2f + 0.25f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            return false;

        IsDescending = true;
        agent.ResetPath();
        agent.isStopped = true;
        MoveDownhill();
        return true;
    }

    private void MoveDownhill()
    {
        var rb = ctx.rb3D;
        Vector3 direction = chaseGround - rb.position;
        direction.y = 0f;
        float height = rb.position.y - hover.StandingHeight;
        Vector3 desired = Vector3.zero;
        if (direction.sqrMagnitude > 0.01f && chaseGround.y < height - 0.1f)
        {
            direction.Normalize();
            float probeDistance = Mathf.Max(hover.BodyRadius * 2f, ctx.agent.speed * Time.fixedDeltaTime);
            Vector3 probe = new Vector3(rb.position.x, height + 0.2f, rb.position.z) +
                direction * probeDistance;
            if (hover.TryGetGroundBelow(probe, height - chaseGround.y + 2f, out RaycastHit ahead) &&
                ahead.point.y <= height + 0.05f && Vector3.Dot(ahead.normal, direction) >= -0.05f)
                desired = direction * ctx.agent.speed;
        }
        Vector3 planar = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        planar = Vector3.MoveTowards(planar, desired, acceleration * Time.fixedDeltaTime);
        // Gravity and the solid capsule handle the drop; never add an uphill or jump impulse.
        rb.linearVelocity = new Vector3(planar.x, Mathf.Min(0f, rb.linearVelocity.y), planar.z);
        if (planar.sqrMagnitude > 0.01f)
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(planar),
                1f - Mathf.Exp(-turnSpeed * Time.fixedDeltaTime)));
    }

    public void Stop()
    {
        IsDescending = false;
        pursuingDescent = false;
        if (ctx.agent != null && ctx.agent.isActiveAndEnabled && ctx.agent.isOnNavMesh)
        {
            ctx.agent.ResetPath();
            ctx.agent.isStopped = true;
        }

        if (ctx.rb3D != null)
        {
            Vector3 velocity = ctx.rb3D.linearVelocity;
            ctx.rb3D.linearVelocity = new Vector3(0f, velocity.y, 0f);
        }
    }

    private void Warn(string message)
    {
        if (lastWarning == message) return;
        lastWarning = message;
        Debug.LogWarning("[EnemyNavigation] " + message, ctx.transform);
    }
}