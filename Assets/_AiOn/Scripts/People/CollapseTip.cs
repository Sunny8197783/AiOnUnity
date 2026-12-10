using UnityEngine;

namespace AiOn.People
{
    /// <summary>
    /// UnityPerson "collapse" (the shelter CPR cutscene): the model tips back from where it is toward a slump over a
    /// moment, eased out, while its clip keeps playing. There is no fall clip in the Rocketbox set; the cutscene cuts to
    /// the lying pose on the fall, and any next SetAnim removes this. No statics, nothing allocates per frame.
    /// </summary>
    public sealed class CollapseTip : MonoBehaviour
    {
        Quaternion _from, _to;
        float _seconds = 0.55f, _t;

        public void Begin(Quaternion from, Quaternion to, float seconds)
        {
            _from = from; _to = to; _seconds = Mathf.Max(0.01f, seconds); _t = 0f;
            transform.localRotation = from;
            enabled = true;
        }

        /// <summary>Stops at once (the caller sets the next pose this frame) and goes away at the end of the frame.</summary>
        public void Stop()
        {
            enabled = false;
            Destroy(this);
        }

        void Update()
        {
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / _seconds);
            k = 1f - (1f - k) * (1f - k); // ease out: the weight goes at once, then settles
            transform.localRotation = Quaternion.Slerp(_from, _to, k);
            if (_t >= _seconds) enabled = false; // hold the slump until the next pose
        }
    }
}
