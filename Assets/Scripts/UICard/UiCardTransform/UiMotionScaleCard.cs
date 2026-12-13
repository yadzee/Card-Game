using UnityEngine;

namespace Tools.UI.Card
{
    public class UiMotionScaleCard : UiMotionBaseCard
    {
        private bool _curveDriven;
        private Vector3 _curveStartScale;
        private float _curveDuration;
        private float _curveElapsed;
        private AnimationCurve _curve;

        //--------------------------------------------------------------------------------------------------------------

        public UiMotionScaleCard(IUiCard handler) : base(handler)
        {
        }

        public override void Execute(Vector3 scale, float speed, float delay = 0, bool withZ = false)
        {
            _curveDriven = false;
            base.Execute(scale, speed, delay, withZ);
        }

        public void ExecuteWithCurve(Vector3 scale, float duration, AnimationCurve curve)
        {
            _curveDriven = true;
            _curveStartScale = Handler.transform.localScale;
            _curveDuration = Mathf.Max(0.01f, duration);
            _curveElapsed = 0f;
            _curve = curve;
            Target = scale;
            IsOperating = true;
        }

        //--------------------------------------------------------------------------------------------------------------

        protected override bool CheckFinalState()
        {
            if (_curveDriven)
                return _curveElapsed >= _curveDuration;

            var delta = Target - Handler.transform.localScale;
            return delta.magnitude <= Threshold;
        }

        protected override void OnMotionEnds()
        {
            Handler.transform.localScale = Target;
            IsOperating = false;
            _curveDriven = false;
        }

        protected override void KeepMotion()
        {
            if (_curveDriven)
            {
                _curveElapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(_curveElapsed / _curveDuration);
                var easedProgress = _curve != null ? _curve.Evaluate(progress) : progress;
                Handler.transform.localScale = Vector3.LerpUnclamped(_curveStartScale, Target, easedProgress);
                return;
            }

            var current = Handler.transform.localScale;
            var amount = Time.deltaTime * Speed;
            Handler.transform.localScale = Vector3.Lerp(current, Target, amount);
        }
    }
}
