using UnityEngine;

namespace PixelFlow.Architecture.Gameplay.Conveyor
{
    public class ConveyorManager : MonoBehaviour
    {
        [SerializeField] private PixelFlowConveyorLoop conveyorLoop;

        public PixelFlowConveyorLoop ConveyorLoop => conveyorLoop;

        private void Reset()
        {
            conveyorLoop ??= GetComponent<PixelFlowConveyorLoop>();
        }
    }
}
