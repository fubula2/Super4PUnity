using System;
using UnityEngine.Events;
using UnityEngine.EventSystems;


namespace UnityEngine.UI
{
    /// <summary>
    /// A custom button adds other click functionality
    /// </summary>
    [AddComponentMenu("UI/ExButton", 30)]
    public class ExButton : Button {

        [Serializable]
        /// <summary>
        /// Function definition for a button click event.
        /// </summary>
        public new class ButtonClickedEvent : UnityEvent {}

        // Event delegates triggered on click.
        // [SerializeField]
        // private ButtonClickedEvent m_OnClick = new ButtonClickedEvent();
        [SerializeField]
        private ButtonClickedEvent m_OnRightClick = new ButtonClickedEvent();

        public ButtonClickedEvent onRightClick
        {
            get { return m_OnRightClick; }
            set { m_OnRightClick = value; }
        }

        //public ButtonClickedEvent onRightClick;

        //Holding the button down for a moment (touch, mouse or trackpad)
        [SerializeField]
        private ButtonClickedEvent m_OnLongPress = new ButtonClickedEvent();
        public ButtonClickedEvent onLongPress { get { return m_OnLongPress; } set { m_OnLongPress = value; } }
        public bool EnableLongPress;
        public float LongPressSeconds = 0.6f;
        private float pressStart = -1f;
        private bool longPressFired;

        override public void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            longPressFired = false;
            if(EnableLongPress && IsActive() && IsInteractable() && eventData.button == PointerEventData.InputButton.Left) { pressStart = Time.unscaledTime; }
        }

        override public void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            pressStart = -1f;
        }

        override public void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            pressStart = -1f;
        }

        private void Update()
        {
            if(pressStart < 0f || Time.unscaledTime - pressStart < LongPressSeconds) { return; }
            pressStart = -1f;
            longPressFired = true;
            UISystemProfilerApi.AddMarker("Button.onLongPress", this);
            onLongPress.Invoke();
        }

        protected ExButton()
        {
            //onClick = new ButtonClickedEvent();
            //onRightClick = new ButtonClickedEvent();
        }

        private void LeftClick()
        {
            UISystemProfilerApi.AddMarker("Button.onLeftClick", this);
            onClick.Invoke();
        }

        private void RightClick()
        {
            UISystemProfilerApi.AddMarker("Button.onRightClick", this);
            onRightClick.Invoke();
        }

        override public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsActive() || !IsInteractable())
                return;

            //The release after a long press is not a click
            if (longPressFired) { longPressFired = false; return; }

            if (eventData.button == PointerEventData.InputButton.Left)
                LeftClick();
            else if(eventData.button == PointerEventData.InputButton.Right)
                RightClick();
        }
    }
}