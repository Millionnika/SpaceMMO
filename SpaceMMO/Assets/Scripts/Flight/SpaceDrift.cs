using UnityEngine;

namespace SpaceMMO
{
    public sealed class SpaceDrift : MonoBehaviour
    {
        [SerializeField] private Vector3 drift = new Vector3(1f, 0f, 0f);
        [SerializeField] private Vector3 spin = new Vector3(5f, 11f, 3f);
        [SerializeField, Min(1f)] private float cycleSeconds = 16f;

        private Vector3 origin;
        private float phase;

        private void Awake() => origin = transform.localPosition;

        private void Update()
        {
            phase = Mathf.Repeat(phase + Time.deltaTime / cycleSeconds, 1f);
            transform.localPosition = origin + drift * Mathf.Sin(phase * 2f * Mathf.PI);
            transform.Rotate(spin * Time.deltaTime, Space.Self);
        }
    }
}
