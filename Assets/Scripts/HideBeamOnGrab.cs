using Oculus.Interaction;
using UnityEngine;

public class HideBeamOnGrab : MonoBehaviour
{
    [SerializeField] private Grabbable grabbable;
    [SerializeField] private GameObject beam;

    private int selectCount = 0;

    private void Awake()
    {
        if (grabbable == null)
            grabbable = GetComponent<Grabbable>();
    }

    private void OnEnable()
    {
        selectCount = 0;
        if (beam != null) beam.SetActive(true);
        grabbable.WhenPointerEventRaised += OnPointerEvent;
    }

    private void OnDisable()
    {
        grabbable.WhenPointerEventRaised -= OnPointerEvent;
    }

    private void OnPointerEvent(PointerEvent evt)
    {
        if (beam == null) return;

        switch (evt.Type)
        {
            case PointerEventType.Select:
                selectCount++;
                beam.SetActive(false);
                break;

            case PointerEventType.Unselect:
            case PointerEventType.Cancel:
                selectCount = Mathf.Max(0, selectCount - 1);
                if (selectCount == 0)
                    beam.SetActive(true);
                break;
        }
    }
}