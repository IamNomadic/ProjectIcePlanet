using UnityEngine;

[CreateAssetMenu(menuName = "Enemy/States/follow", fileName = "followBehaviour")]
public class FollowBehaviour : EnemyStateBehaviour
{
    // Chasing can descend to a lower NavMesh island; it cannot use that route in reverse.
    [Tooltip("Distance the yeti stops from the player, measured along the path.")]
    public float followDistance = 6f;

    public float repathInterval = 0.25f;
    public float repathMoveThreshold = 0.75f;
    public float turnSpeed = 8f;

    [Tooltip("Maximum ground-search distance below the player; does not snap sideways to other surfaces.")]
    public float sampleRadius = 4f;

    public float fallbackSpeed = 3.5f;
    public float acceleration = 60f;

    private float nextRepath;
    private Vector3 lastGoal;
    private bool hasGoal;
    private bool warnedAboutPlayer;
    private EnemyNavigation navigation;

    public override void Enter(StateMachineContext ctx)
    {
        nextRepath = 0f;
        hasGoal = false;
        warnedAboutPlayer = false;
        float speed = ctx.data != null && ctx.data.enemySpeed > 0f ? ctx.data.enemySpeed : fallbackSpeed;
        navigation = new EnemyNavigation(ctx, speed, followDistance, acceleration, turnSpeed);
    }

    public override void Execute(StateMachineContext ctx)
    {
        if (ctx.player == null)
        {
            navigation.Stop();
            if (!warnedAboutPlayer)
            {
                Debug.LogWarning("[FollowBehaviour] No PlayerStats found in scene.", ctx.transform);
                warnedAboutPlayer = true;
            }

            return;
        }

        if (Time.time < nextRepath) return;
        nextRepath = Time.time + Mathf.Max(0.05f, repathInterval);

        Vector3 playerPosition = ctx.player.transform.position;
        if (!navigation.IsDescending && hasGoal && (playerPosition - lastGoal).sqrMagnitude <
            repathMoveThreshold * repathMoveThreshold && ctx.agent.hasPath &&
            !ctx.agent.isPathStale && ctx.agent.pathStatus == UnityEngine.AI.NavMeshPathStatus.PathComplete)
            return;

        hasGoal = navigation.TrySetChaseDestination(playerPosition, sampleRadius);
        if (hasGoal) lastGoal = playerPosition;
    }

    public override void FixedExecute(StateMachineContext ctx)
    {
        navigation.FixedExecute();
    }

    public override void Exit(StateMachineContext ctx)
    {
        navigation.Stop();
    }
}