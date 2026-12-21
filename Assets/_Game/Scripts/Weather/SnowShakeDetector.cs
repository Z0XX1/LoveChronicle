using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace LoveChronicle.Weather
{
    internal sealed class SnowShakeDetector
    {
        private const float CooldownSeconds = 0.75f;
        private const float MinimumReversalSeconds = 0.05f;
        private Sensor _sensor;
        private Vector3Control _acceleration;
        private bool _enabledByUs;
        private bool _subtractGravity;
        private Vector3 _gravity;
        private bool _hasSample;
        private double _lastSampleTime;
        private double _lastImpulseTime = double.NegativeInfinity;
        private double _cooldownUntil;
        private Vector3 _lastImpulse;

        public void SetActive(bool active)
        {
            if (!active)
            {
                Stop();
                return;
            }

            if (_sensor != null && _sensor.added)
            {
                return;
            }

            Stop();
            if (LinearAccelerationSensor.current != null)
            {
                var linear = LinearAccelerationSensor.current;
                _sensor = linear;
                _acceleration = linear.acceleration;
                _subtractGravity = false;
            }
            else if (Accelerometer.current != null)
            {
                var accelerometer = Accelerometer.current;
                _sensor = accelerometer;
                _acceleration = accelerometer.acceleration;
                _subtractGravity = true;
            }

            if (_sensor == null)
            {
                return;
            }

            _enabledByUs = !_sensor.enabled;
            if (_enabledByUs)
            {
                InputSystem.EnableDevice(_sensor);
                _sensor.samplingFrequency = 50f;
            }
        }

        public bool TryDetect(float threshold, float reversalWindow, out Vector3 impulse)
        {
            impulse = Vector3.zero;
            if (_sensor == null || !_sensor.added || !_sensor.enabled)
            {
                return false;
            }

            var sampleTime = _sensor.lastUpdateTime;
            if (_hasSample && sampleTime <= _lastSampleTime)
            {
                return false;
            }

            var sample = _acceleration.ReadValue();
            if (!_hasSample)
            {
                _hasSample = true;
                _lastSampleTime = sampleTime;
                _gravity = sample;
                return false;
            }

            var elapsed = Mathf.Clamp((float)(sampleTime - _lastSampleTime), 0f, 0.1f);
            _lastSampleTime = sampleTime;
            if (_subtractGravity)
            {
                _gravity = Vector3.Lerp(_gravity, sample, 1f - Mathf.Exp(-elapsed / 0.35f));
                sample -= _gravity;
            }

            if (sampleTime < _cooldownUntil || sample.sqrMagnitude < threshold * threshold)
            {
                return false;
            }

            var separation = sampleTime - _lastImpulseTime;
            if (separation <= reversalWindow &&
                Vector3.Dot(_lastImpulse.normalized, sample.normalized) < -0.35f)
            {
                if (separation < MinimumReversalSeconds)
                {
                    return false;
                }

                impulse = sample;
                _cooldownUntil = sampleTime + CooldownSeconds;
                _lastImpulseTime = double.NegativeInfinity;
                return true;
            }

            if (separation > reversalWindow)
            {
                _lastImpulseTime = sampleTime;
                _lastImpulse = sample;
            }

            return false;
        }

        public void Stop()
        {
            if (_enabledByUs && _sensor != null && _sensor.added)
            {
                InputSystem.DisableDevice(_sensor);
            }

            _sensor = null;
            _acceleration = null;
            _enabledByUs = false;
            _hasSample = false;
            _lastImpulseTime = double.NegativeInfinity;
            _cooldownUntil = 0d;
        }
    }
}
