using UnityEngine;

[CreateAssetMenu(menuName = "Enemy/States/wander", fileName = "wanderBehaviour")]
public class WanderBehaviour : EnemyStateBehaviour
{
    public float wanderRadius = 5f;
    public float moveSpeed = 2.5f;
    public float pickInterval = 2.5f;
    public float arriveThreshold = 0.25f;

    private Vector3 origin;
    private float nextPickTime;
    private EnemyNavigation navigation;

    public override void Enter(StateMachineContext ctx)
    {
        origin = ctx.transform.position;
        nextPickTime = 0f;
        navigation = new EnemyNavigation(ctx, moveSpeed, arriveThreshold, 20f, 8f);
    }

    public override void Execute(StateMachineContext ctx)
    {
        if (!navigation.Synchronize() || Time.time < nextPickTime) return;
        nextPickTime = Time.time + Mathf.Max(0.1f, pickInterval);
        for (int i = 0; i < 8; i++)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 target = origin + new Vector3(offset.x, 0f, offset.y);
            if (navigation.TrySetDestination(target, wanderRadius + 4f))
                return;
        }

        navigation.Stop();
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