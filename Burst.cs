// Burst.cs - Slinger Mega Barrel Bomb: aimed shots of the Sword & Shield in Slinger Burst mode.
//
// With a drawn weapon, aiming and shooting is the same action for every weapon, and one byte of that action says whether it fires a
// normal shot or a slinger burst. Only the Sword & Shield's two shooting actions have it set, and they are used in its Slinger Burst mode.
// While a barrel is loaded this byte is 0, so that such a shot is a normal one and can carry the barrel; otherwise it is the game's 1.
// The slinger mode itself is not touched: it stays what the player, the game or SnsBurstFirst made it.
//
// The game makes new actions, with the byte set, whenever the weapon changes. An action is written only while it is in the hunter's own
// list and looks exactly as expected.
using System;

namespace SlingerMegaBarrel
{
    internal sealed class AimedBurst
    {
        private readonly long[] _changed = new long[Game.BurstActions.Length];   // actions whose byte is 0 because of this class

        // The Sword & Shield is in the hunter's hands or on the back, and its aimed shots are normal ones now.
        public bool Normal { get; private set; }

        // Every frame on the game thread. true when something was changed.
        public bool Set(long hunter, bool normal)
        {
            bool all = true, wrote = false;
            for (int i = 0; i < _changed.Length; i++)
            {
                long action = Game.BurstAction(hunter, i);
                if (action == 0 || !Mem.TryRead(action + Game.IsBurst, out byte burst)) { all = false; continue; }
                if (action != _changed[i]) _changed[i] = 0;   // new actions: the game has deleted the old ones
                if (normal)
                {
                    if (burst == 1 && Mem.TryWrite(action + Game.IsBurst, (byte)0)) { _changed[i] = action; wrote = true; }
                    else if (burst != 0) all = false;
                }
                else if (_changed[i] != 0)
                {
                    if (burst == 0) { if (!Mem.TryWrite(action + Game.IsBurst, (byte)1)) continue; wrote = true; }
                    _changed[i] = 0;
                }
            }
            Normal = normal && all;
            return wrote;
        }
    }
}
