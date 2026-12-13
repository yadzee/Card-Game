using UnityEngine;

namespace Tools.UI.Card
{
    public class UiMotionMovementCard : UiMotionBaseCard
    {
        private bool _curveDriven;
        private Vector3 _curveStartPosition;
        private float _curveDuration;
        private float _curveElapsed;
        private AnimationCurve _curve;

        public UiMotionMovementCard(IUiCard handler) : base(handler)
        {
        }

        bool WithZ { get; set; }

        public override void Execute(Vector3 position, float speed, float delay, bool withZ)
        {
            _curveDriven = false;
            WithZ = withZ;
            base.Execute(position, speed, delay, withZ);
        }

        public void ExecuteWithCurve(Vector3 position, float duration, AnimationCurve curve, bool withZ)
        {
            WithZ = withZ;
            _curveDriven = true;
            _curveStartPosition = Handler.transform.position;
            _curveDuration = Mathf.Max(0.01f, duration);
            _curveElapsed = 0f;
            _curve = curve;
            Target = position;
            IsOperating = true;
        }

        protected override void OnMotionEnds()
        {
            _curveDriven = false;
            WithZ = false;
            IsOperating = false;
            var target = Target;
            target.z = Handler.transform.position.z;
            Handler.transform.position = target;
            base.OnMotionEnds();
        }

        protected override void KeepMotion()
        {
            if (_curveDriven)
            {
                _curveElapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(_curveElapsed / _curveDuration);
                var easedProgress = _curve != null ? _curve.Evaluate(progress) : progress;
                var curvedPosition = Vector3.LerpUnclamped(_curveStartPosition, Target, easedProgress);
                if (!WithZ)
                    curvedPosition.z = Handler.transform.position.z;
                Handler.transform.position = curvedPosition;
                return;
            }

            var current = Handler.transform.position;
            var amount = Speed * Time.deltaTime;
            var delta = Vector3.Lerp(current, Target, amount);
            if (!WithZ)
                delta.z = Handler.transform.position.z;
            Handler.transform.position = delta;
        }

        protected override bool CheckFinalState()
        {
            if (_curveDriven)
                return _curveElapsed >= _curveDuration;

            var distance = Target - Handler.transform.position;
            if (!WithZ)
                distance.z = 0;
            return distance.magnitude <= Threshold;
        }
    }
}
