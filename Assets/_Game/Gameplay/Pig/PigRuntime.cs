namespace PixelFlow.Architecture.Gameplay.Pig
{
    [System.Serializable]
    public class PigRuntime
    {
        public int id;
        public PigColor color;
        public int ammoCurrent;
        public int ammoMax;
        public PigState state;
        public int currentLap;
        public int currentPathIndex;
        public int waitingSlotIndex = -1;
        public float moveSpeed;
        public float fireCooldown;
        public float lastFireTime;
    }
}
