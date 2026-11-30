using UnityEngine;

// swings this object on an arc under a pivot, in game time so bullet time slows it
// if it gets swapped away it snaps back onto the arc next frame, so it can be used again
public class SwingMover : MonoBehaviour, IResettable
{
    [SerializeField] private Transform pivot;
    [SerializeField] private float length = 4f;
    // degrees either side of straight down
    [SerializeField] private float angle = 55f;
    // seconds for a full there and back
    [SerializeField] private float period = 2f;
    // 0 to 1, where in the swing it starts, so two swings can be out of step
    [SerializeField] private float startPhase = 0f;
    // optional, stretched from the pivot to this object
    [SerializeField] private Transform rope;

    private float time;

    private void Start() => Apply();

    private void Update()
    {
        time += Time.deltaTime;
        Apply();
    }

    // the room reset starts every swing from the same point, so each attempt is the same
    public void ResetState()
    {
        time = 0f;
        Apply();
    }

    private void Apply()
    {
        if (pivot == null) return;

        float swing = angle * Mathf.Sin((time / period + startPhase) * Mathf.PI * 2f);
        Vector3 down = Quaternion.AngleAxis(swing, pivot.forward) * Vector3.down;
        transform.position = pivot.position + down * length;

        if (rope == null) return;
        rope.position = pivot.position + down * (length * 0.5f);
        rope.up = -down;
    }
}
