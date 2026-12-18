namespace MarsGame
{
    public enum ResourceKind { Ice, Iron, Silicon }

    /// <summary>Price in resources.</summary>
    public readonly struct Cost
    {
        public const int Kinds = 3;

        public readonly int Ice;
        public readonly int Iron;
        public readonly int Silicon;

        public int Total => Ice + Iron + Silicon;

        public Cost(int ice, int iron, int silicon)
        {
            Ice = ice;
            Iron = iron;
            Silicon = silicon;
        }

        public int this[ResourceKind kind] => kind switch
        {
            ResourceKind.Ice => Ice,
            ResourceKind.Iron => Iron,
            _ => Silicon
        };
    }
}
