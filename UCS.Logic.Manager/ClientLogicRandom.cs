namespace UCS.Logic.Manager;

/// <summary>
/// Bit-for-bit implementation of Boom Beach 30.125's native LogicRandom.
/// Keep this separate from System.Random: reward-card generation is a wire/gameplay
/// contract, not general-purpose or cryptographic randomness.
/// </summary>
internal sealed class ClientLogicRandom
{
	private int state;

	internal ClientLogicRandom(int seed = 0)
	{
		state = seed;
	}

	internal int State => state;

	internal void SetSeed(int seed)
	{
		// The client stores zero unchanged. Zero is remapped only when the first
		// positive-bound Rand call advances the generator.
		state = seed;
	}

	internal int Rand(int max)
	{
		if (max < 1)
		{
			return 0;
		}

		state = Iterate(state);

		// Do not use Math.Abs. The native uses wrapping two's-complement
		// negation; unchecked(-state) expresses that contract directly. (This
		// particular xorshift cannot emit int.MinValue, but keeping the exact
		// operation avoids a needless semantic difference.)
		int magnitude = state >= 0 ? state : unchecked(-state);
		return magnitude % max;
	}

	internal static int Iterate(int value)
	{
		unchecked
		{
			if (value == 0)
			{
				value = -1;
			}

			value ^= value << 13;
			value ^= value >> 17; // Signed int makes this an arithmetic shift.
			value ^= value << 5;
			return value;
		}
	}
}
