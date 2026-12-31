using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FlockFive
{
    // Read the position while the event is being processed. By Update a short
    // tap can already be up, with a different position and even a reused slot.
    public sealed class GardenPressInput : System.IDisposable
    {
        readonly InputAction _press = new InputAction(type: InputActionType.PassThrough);
        readonly List<(Vector2 position, int id)> _downs = new List<(Vector2, int)>(2);
        int _next;
        double _mouseEchoUntil = double.NegativeInfinity;
        bool _touchThisFrame;

        public GardenPressInput()
        {
            _press.AddBinding("<Touchscreen>/touch*/press");
            _press.AddBinding("<Mouse>/leftButton");
            _press.performed += OnEdge;
            _press.Enable();
        }

        public void Dispose()
        {
            _press.Disable();
            _press.performed -= OnEdge;
            _press.Dispose();
        }

        void OnEdge(InputAction.CallbackContext edge)
        {
            if (edge.control.parent is TouchControl touch)
            {
                // A synthesized mouse can arrive first, or just after the up.
                // Keep the old repeat window only for that second device.
                if (!_touchThisFrame) _downs.Clear();
                _touchThisFrame = true;
                _mouseEchoUntil = edge.time + 0.10;
                var phase = touch.phase.ReadValue();
                int id = touch.touchId.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.Began)
                    _downs.Add((touch.position.ReadValue(), id));
                else if (phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    for (int i = _downs.Count - 1; i >= _next; i--)
                        if (_downs[i].id == id) { _downs.RemoveAt(i); break; }
                }
            }
            else if (edge.control.device is Mouse mouse && mouse.leftButton.isPressed
                && !_touchThisFrame && edge.time > _mouseEchoUntil
                && !(Touchscreen.current?.primaryTouch.press.isPressed ?? false))
                _downs.Add((mouse.position.ReadValue(), PlayPointer.MouseId));
        }

        public bool TryTake(out Vector2 position, out int id)
        {
            if (_next >= _downs.Count)
            {
                position = default;
                id = int.MinValue;
                return false;
            }
            (position, id) = _downs[_next++];
            return true;
        }

        // A blocked press must never play later, e.g. after closing a card.
        public void EndFrame()
        {
            _downs.Clear();
            _next = 0;
            _touchThisFrame = false;
        }
    }
}
