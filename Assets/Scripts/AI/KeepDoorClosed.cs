using UnityEngine;

// Keeps a door permanently closed. The pack's DoorMech is switched off so it cannot
// open, close or snap the door to a default rotation. NavMesh agents still walk through.
[DisallowMultipleComponent]
public class KeepDoorClosed : MonoBehaviour
{
    private Quaternion closedRotation;

    private void Awake()
    {
        closedRotation = transform.rotation;

        DoorMech mech = GetComponent<DoorMech>();
        if (mech != null)
        {
            mech.doorBool = false;
            mech.CloseRotation = transform.eulerAngles;
            mech.OpenRotation = transform.eulerAngles;
            mech.enabled = false;
        }
    }

    private void LateUpdate()
    {
        transform.rotation = closedRotation;
    }
}