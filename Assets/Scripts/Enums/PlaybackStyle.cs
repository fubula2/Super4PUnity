public enum PlaybackStyle
{
    Loop = 0,
    Order = 1,
	Random = 2,
    HalfRandom = 3,    //usually the next one, but a 50% chance of a random one (see RandomMix)
    LightRandom = 4    //usually the next one, but a 20% chance of a random one
}