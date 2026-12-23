// Game.cs - Slinger Mega Barrel Bomb: what the mod knows about the game, and every call into it.
//
// The code places are found by their bytes, each exactly once; Locate says which part has to stay off when one is missing.
// Reads and writes go through Mem and cannot fault. The calls (Create, UseItem, GiveItem, BlowUp) are made on the game's thread only,
// from OnUpdate.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Memory;

namespace SlingerMegaBarrel
{
    // what a barrel looks like right now
    internal enum BarrelLook { Ready, NotReady, Blown, Removed, Gone, Odd }

    internal static unsafe class Game
    {
        public const uint Build421810 = 0x66D13CB6;      // PE timestamp of game build 421810

        // ---------- the code places ----------
        // "shoot the slinger at the aimed point" (hunter), returns the flying shot. Slinger bursts and the clutch claw use others.
        internal const string ShootPattern = "48 89 5C 24 08 57 48 83 EC 40 C6 81 6E E1 00 00 00 48 8B F9 C7 81 98 82 00 00 02 00 00 00";
        // "make a placeable thing" (kind, floor, hunter). The bytes are 0x22 behind its start, so that it is also found while another mod
        // hooks the function; a call then passes through that mod's hook.
        internal const string CreatePattern = "44 8B E2 8B E9 48 85 FF 74 30 33 F6 8B DE";
        internal const int CreateBack = 0x22;
        // "use up an item from the pouch" (hunter, item, how many): what the game calls when a barrel is placed
        internal const string UseItemPattern = "48 89 5C 24 08 48 89 74 24 10 57 48 83 EC 50 8B F2 48 8B F9 48 8B D1 41 8B D8";
        // "give or take an item" (item, how many, 0 = pouch or 1 = box, status), returns how many were left over
        internal const string GiveItemPattern = "48 89 5C 24 08 48 89 6C 24 10 48 89 74 24 18 57 48 83 EC 20 49 8B F9 41 8B E8 8B F2 8B D9 81 F9 ? ? ? ?";
        // "the hunter's place in the room" (hunter, which room)
        internal const string PlacePattern = "44 8B C2 48 8B 91 00 26 01 00 48 8B 0D ? ? ? ? E9";
        // inside the barrel's own update: it blows up when byte +0xC70 is 0. The bytes are 0x1B behind the start.
        internal const string TriggerPattern = "48 8B 89 58 0C 00 00 48 85 C9 74 06 F6 41 0C 0E 75 0D 80 BF 70 0C 00 00 00 75 04 B3 01";
        internal const int TriggerBack = 0x1B;
        // "blow up, unless it already did" (barrel): the second way to set it off
        internal const string BlowUpPattern = "40 57 48 81 EC 30 01 00 00 83 B9 FC 0B 00 00 00 48 8B F9 0F 85 93 00 00 00";
        // the lock on the game's list of units: where the flag and the pointer to the list's owner are
        internal const string LockFlagPattern =
            "80 79 30 00 48 89 74 24 50 4C 89 74 24 58 75 09 80 3D ? ? ? ? 00 74 0A 48 83 C1 08 FF 15 ? ? ? ? 48 69 F5 F8 00 00 00 4C 8B F5";
        internal const string LockOwnerPattern = "8B 4F 20 E8 ? ? ? ? 4C 8B 4F 28 4D 8B C6 48 8B 0D ? ? ? ? 8B D0 40 88 74 24 20 E8";

        // the method tables of the barrel and of the flying slinger shot, from the start of the exe
        internal const long BarrelTableAt = 0x345BB00, StoneTableAt = 0x34CEEA0;
        // the Sword & Shield's two actions that fire a slinger burst: their numbers in the weapon's action list and their method tables
        internal static readonly (int Number, long TableAt)[] BurstActions = { (46, 0x337DE88), (47, 0x337DEF0) };
        private const int BarrelUpdateEntry = 50 * 8, BarrelBlowEntry = 87 * 8;

        internal static long ShootAt, CreateAt, UseItemAt, GiveItemAt, PlaceAt, BlowUpAt;
        internal static long Exe, BarrelTable, StoneTable;
        internal static long LockFlag, LockOwner;

        // ---------- offsets ----------
        // hunter
        public const int Position = 0x160, Turn = 0x170, UnitState = 0xC;
        private const int HunterFloor = 0x6F2C, HunterFlags = 0x8938, HunterAim = 0x893C, HunterCutscene = 0x561;
        private const int ActionLists = 0x6230, ActionSet = 0x6274, ActionName = 0x20, ActionOwner = 0x28, WeaponSet = 3;
        public const int IsBurst = 0x56;                 // of an action that fires the slinger: 1 = a burst, 0 = a normal shot
        private const int AimedPoint = 0x7D40, LastShot = 0xDED8, AmmoType = 0x8208, AmmoCount = 0x7E20, NetReady = 0x8280, NoAmmo = 0x1E;
        // the flying shot
        private const int StoneOwner = 0xB40, StoneDirection = 0xC30, StoneFlown = 0xE24, StoneEnd = 0x1B90, StoneHitMonster = 0x3281, StoneAmmo = 0x3414, StoneMode = 0x3478;
        // barrel
        private const int Model = 0xB98, Collision = 0x878, Health = 0x888, HealthNow = 0x64, Kind = 0x8D8, Flags = 0x928, Flags2 = 0x92C;
        private const int Checked = 0xBD4, NetNumber = 0xBE4, Blast = 0xBFC, NetMode = 0xC08, Hunter = 0xC20, Holder = 0xC58, Fuse = 0xC70, BlastDone = 0xC71;
        private const uint PlacedBit = 0x400000, HittableBit = 2, RemoveBit = 0x800;
        private const int MegaBarrel = 0x41;
        public const int MegaBarrelItem = 76;
        // area system
        private const int Stage = 0xD328;
        public const int TrainingArea = 504;
        // save data
        private const int PouchAt = 0x38080, PouchSlots = 24, BoxAt = 0x38A08, BoxSlots = 200;

        // ---------- finding the code ----------
        // What is missing, or null. Without these parts there is no barrel at all.
        public static string WhyOff;
        // Without this only shots that use up nothing are possible.
        public static string WhyNoPouch;
        public static string WhyNoBox;
        public static string WhyNoSecondWay;

        // scan: all addresses of a byte pattern. exe: the start of the exe.
        public static void Locate(long exe, Func<string, List<long>> scan)
        {
            WhyOff = WhyNoPouch = WhyNoBox = WhyNoSecondWay = null;
            var off = new List<string>();
            ShootAt = One(scan, ShootPattern, "the slinger shot", off);
            long create = One(scan, CreatePattern, "making a barrel", off);
            CreateAt = create == 0 ? 0 : create - CreateBack;
            PlaceAt = One(scan, PlacePattern, "the hunter's place", off);
            long trigger = One(scan, TriggerPattern, "the barrel's fuse", off);
            long flag = One(scan, LockFlagPattern, "the unit lock", off), owner = One(scan, LockOwnerPattern, "the unit list", off);
            LockFlag = flag != 0 && Mem.TryRead(flag + 18, out int a) ? flag + 23 + a : 0;
            LockOwner = owner != 0 && Mem.TryRead(owner + 18, out int b) ? owner + 22 + b : 0;
            Exe = exe;
            BarrelTable = exe + BarrelTableAt;
            StoneTable = exe + StoneTableAt;
            // the table must belong to the very object whose fuse was found
            if (trigger != 0 && (!Mem.TryRead(BarrelTable + BarrelUpdateEntry, out long update) || update != trigger - TriggerBack)) off.Add("the barrel's fuse is not where it should be");
            if (off.Count > 0) WhyOff = string.Join("; ", off);

            var part = new List<string>();
            UseItemAt = One(scan, UseItemPattern, "using up an item", part);
            WhyNoPouch = part.Count > 0 ? part[0] : null;
            part.Clear();
            GiveItemAt = One(scan, GiveItemPattern, "taking an item from the box", part);
            WhyNoBox = part.Count > 0 ? part[0] : null;
            part.Clear();
            BlowUpAt = One(scan, BlowUpPattern, "the second way to set a barrel off", part);
            if (BlowUpAt != 0 && (!Mem.TryRead(BarrelTable + BarrelBlowEntry, out long blow) || blow != BlowUpAt)) { part.Add("the second way to set a barrel off is not where it should be"); BlowUpAt = 0; }
            WhyNoSecondWay = part.Count > 0 ? part[0] : null;
        }

        private static long One(Func<string, List<long>> scan, string pattern, string what, List<string> missing)
        {
            var hits = scan(pattern);
            if (hits != null && hits.Count == 1) return hits[0];
            missing.Add($"{what} was found {hits?.Count ?? 0} times instead of once");
            return 0;
        }

        // ---------- the state of the game ----------
        internal static Func<long> FindArea = () => SingletonManager.GetSingleton("sMhArea")?.Instance ?? 0;
        internal static Func<long> FindSaves = () => SingletonManager.GetSingleton("sUserData")?.Instance ?? 0;
        internal static Func<long> SaveSize = () => MtDti.Find("cUserData")?.Size ?? 0;
        private static long _area, _saves, _saveSize;
        private static double _areaAgain, _savesAgain;
        internal static void Forget() { _area = _saves = _saveSize = 0; _areaAgain = _savesAgain = 0; }

        // The loader writes a line to its log for a system it does not know, so a missing one is asked for only now and then.
        private static long Area(double now)
        {
            if (_area != 0 || now < _areaAgain) return _area;
            _areaAgain = now + 5;
            try { _area = FindArea(); } catch { _area = 0; }
            return _area;
        }

        private static readonly byte[] AreaA = new byte[0x50], AreaB = new byte[0x4C];

        // The number of the map; null with the reason while an area is being loaded.
        public static int? StageNow(double now, out string why)
        {
            why = null;
            long area = Area(now);
            if (area == 0) { why = "the area system was not found"; return null; }
            if (!Mem.TryReadBytes(area + 0xD2E8, AreaA, AreaA.Length) || !Mem.TryReadBytes(area + 0x803C, AreaB, AreaB.Length)) { why = "the area cannot be read"; _area = 0; return null; }
            int stage = BitConverter.ToInt32(AreaA, Stage - 0xD2E8), count = BitConverter.ToInt32(AreaB, 0);
            if (AreaA[0x48] != 0) why = "stage change";
            else if (AreaA[0] != 0) why = "the areas are being built";
            else if (AreaA[0x2C] != 0) why = "back to the title";
            else if (BitConverter.ToInt32(AreaA, 0x4C) != stage) why = "the stage has just changed";
            else if (BitConverter.ToInt64(AreaB, 4) != 0) why = "area change";
            else if (count < 1) why = "no area";
            else
            {
                long last = BitConverter.ToInt64(AreaB, 12 + (Math.Min(count, 8) - 1) * 8);
                if (!Mem.Plausible(last) || !Mem.TryRead(last + 0x38, out byte ready) || ready == 0) why = "the area is loading";
            }
            return why == null ? stage : null;
        }

        // maps to hunt in: the regions and the Guiding Lands, the arenas and the special maps, and the training area. Not towns and rooms.
        public static bool IsHuntingStage(int stage) => stage is > 100 and < 300 or >= 401 and < 500 or TrainingArea;

        public static bool Alive(long unit) => unit != 0 && Mem.TryRead(unit + UnitState, out byte s) && (s & 0xE) != 0;
        public static bool PositionOf(long unit, out Vector3 p) => Mem.TryRead(unit + Position, out p) && Finite(p);
        public static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && v.LengthSquared() < 1e12f;
        public static bool Aiming(long hunter) => Mem.TryRead(hunter + HunterAim, out uint f) && (f & 8) != 0;
        // the game's own question before a shot: nothing left of the loaded type (NoAmmo has a count too, always 0), and no capture net
        public static bool SlingerEmpty(long hunter) =>
            Mem.TryRead(hunter + AmmoType, out int type) && type is >= 0 and <= NoAmmo && Mem.TryRead(hunter + AmmoCount + type * 0x18L, out int count) && count < 1
            && Mem.TryRead(hunter + NetReady, out byte net) && net == 0;
        public static bool InCutscene(long hunter) => !Mem.TryRead(hunter + HunterCutscene, out byte b) || b != 0;

        // The game's internal name of what the hunter is doing, for example "Common::RUN"; null when it cannot be read.
        public static string ActionOf(long hunter, out int set, out int id)
        {
            set = id = -1;
            if (!Mem.TryRead(hunter + ActionSet, out long now)) return null;
            set = (int)now;
            id = (int)(now >> 32);
            if (set < 0 || set > 3 || id < 0) return null;
            long list = Mem.Ptr(hunter + ActionLists + set * 0x10L);
            if (list == 0 || !Mem.TryRead(hunter + ActionLists + 8 + set * 0x10L, out uint count) || (uint)id >= count) return null;
            long action = Mem.Ptr(list + id * 8L);
            return action != 0 && Mem.TryRead(action + ActionName, out long text) ? Mem.TryReadName(text) : null;
        }

        // Riding, climbing, jumping and the like: a shot from there stays a normal one. The words are parts of the game's action names.
        private static readonly string[] NotOnFoot = { "RIDE", "WALL", "FALL", "AIR", "JUMP", "TARZAN", "GLIDER", "STICK", "ROPE", "CLIMB", "POLE" };
        public static bool OnFoot(string action)
        {
            if (action == null) return false;
            int at = action.IndexOf("::", StringComparison.Ordinal);
            foreach (var word in (at < 0 ? action : action.Substring(at + 2)).Split('_'))
                if (Array.IndexOf(NotOnFoot, word) >= 0) return false;
            return true;
        }

        // One of BurstActions in the hunter's own list; 0 with another weapon, or when it does not look as expected.
        public static long BurstAction(long hunter, int which)
        {
            var (number, tableAt) = BurstActions[which];
            long list = Mem.Ptr(hunter + ActionLists + WeaponSet * 0x10L);
            if (list == 0 || !Mem.TryRead(hunter + ActionLists + 8 + WeaponSet * 0x10L, out int count) || number >= count) return 0;
            long action = Mem.Ptr(list + number * 8L);
            return action != 0 && Mem.TryRead(action, out long table) && table == Exe + tableAt && Mem.TryRead(action + ActionOwner, out long owner)
                   && (owner == hunter || owner == 0) ? action : 0;
        }

        // Does an aimed shot fire a slinger burst from this action? The Sword & Shield in Slinger Burst mode (unless AimedBurst made it
        // normal), and the Lance that aims from behind its shield. Other weapons aim and shoot normally; their bursts are attacks.
        public static bool SnsBurstAim(string action) => action != null && action.StartsWith("WP_01::SLINGER_WP_ON_", StringComparison.Ordinal);
        public static bool GuardBurstAim(string action) => action != null && action.StartsWith("WP_06::GUARD_SLINGER_", StringComparison.Ordinal);

        // ---------- the flying shot ----------
        public struct Stone { public Vector3 At, Direction; public float Flown; public bool Ended, HitMonster; }

        // false when there is no such shot (any more). hunter: whose shot it must be.
        public static bool ReadStone(long stone, long hunter, out Stone s)
        {
            s = default;
            if (!Mem.TryRead(stone, out long table) || table != StoneTable || !Alive(stone)) return false;
            if (!Mem.TryRead(stone + StoneOwner, out long owner) || owner != hunter) return false;
            if (!PositionOf(stone, out s.At) || !Mem.TryRead(stone + StoneDirection, out s.Direction) || !Mem.TryRead(stone + StoneFlown, out s.Flown)
                || !Mem.TryRead(stone + StoneEnd, out byte end) || !Mem.TryRead(stone + StoneHitMonster, out byte monster)) return false;
            s.Ended = (end & 1) != 0;
            s.HitMonster = monster != 0;             // set by the game when the shot hits any monster, never cleared
            return float.IsFinite(s.Flown);
        }

        // why this shot cannot carry a barrel, or null
        public static string WhyNotNormal(long stone, long hunter)
        {
            if (!Mem.TryRead(stone, out long table)) return "the shot cannot be read";
            if (table != StoneTable) return "another kind of shot";
            if (!Mem.TryRead(stone + StoneOwner, out long owner) || owner != hunter) return "not the hunter's own shot";
            if (!Mem.TryRead(stone + StoneMode, out int mode) || mode != 0) return "a slinger burst or claw shot";
            return null;
        }

        public static string StoneText(long stone, long hunter)
        {
            Mem.TryRead(stone + StoneAmmo, out int ammo);
            Mem.TryRead(hunter + LastShot, out long last);
            Mem.TryRead(hunter + AimedPoint, out Vector3 aimed);
            return $"ammo type {ammo}, the hunter's last shot {(last == stone ? "is this one" : "is another")}, aimed at ({aimed.X:0},{aimed.Y:0},{aimed.Z:0})";
        }

        // ---------- the barrel ----------
        // fresh: a barrel that was just made; the last thing its setup does is to let it be hit
        public static BarrelLook Look(long b, bool fresh = false)
        {
            if (!Mem.TryRead(b, out long table) || table != BarrelTable || !Alive(b)) return BarrelLook.Gone;
            if (!Mem.TryRead(b + Kind, out int kind) || !Mem.TryRead(b + Blast, out int blast) || !Mem.TryRead(b + Flags2, out uint flags2)
                || !Mem.TryRead(b + Flags, out uint flags) || !Mem.TryRead(b + Fuse, out ushort fuse) || !Mem.TryRead(b + UnitState, out int state)
                || !Mem.TryRead(b + Checked, out int grounded) || !Mem.TryRead(b + Holder, out long holder)) return BarrelLook.Gone;
            if (blast != 0 || (fuse >> 8) != 0) return BarrelLook.Blown;
            if ((flags2 & RemoveBit) != 0) return BarrelLook.Removed;
            if (kind != MegaBarrel || holder != 0) return BarrelLook.Odd;
            if (state != 8 || Mem.Ptr(b + Collision) == 0 || Mem.Ptr(b + Model) == 0 || grounded != 1 || (fresh && (flags & HittableBit) == 0)) return BarrelLook.NotReady;
            long health = Mem.Ptr(b + Health);
            if (health == 0 || !Mem.TryRead(health + HealthNow, out float hp)) return BarrelLook.Odd;
            if (!(hp > 0f)) return BarrelLook.Blown;     // hit in this very frame
            return (fuse & 0xFF) == 1 ? BarrelLook.Ready : BarrelLook.Odd;
        }

        // A barrel that this mod made, known without its history: it has a hunter but no number in the room. Barrels that hunters place and
        // those of MultiplyingMegaBarrels have one.
        public static bool IsOurs(long b) =>
            Mem.TryRead(b, out long table) && table == BarrelTable && Mem.TryRead(b + Kind, out int kind) && kind == MegaBarrel
            && Mem.TryRead(b + NetMode, out int mode) && mode == 0 && Mem.TryRead(b + Hunter, out int place) && place is >= 0 and <= 3;

        public static string BarrelText(long b)
        {
            if (!Mem.TryRead(b, out long table)) return "unreadable";
            Mem.TryRead(b + UnitState, out int state); Mem.TryRead(b + Flags, out uint f1); Mem.TryRead(b + Flags2, out uint f2);
            Mem.TryRead(b + Checked, out int grounded); Mem.TryRead(b + Blast, out int blast); Mem.TryRead(b + Fuse, out byte fuse);
            Mem.TryRead(b + BlastDone, out byte done); Mem.TryRead(b + Hunter, out int place); PositionOf(b, out var p);
            Mem.TryRead(Mem.Ptr(b + Health) + HealthNow, out float hp);
            return $"{(table == BarrelTable ? "barrel" : "not a barrel")}, state {state}, 928 {f1:X}, 92C {f2:X}, BD4 {grounded}, BFC {blast}, C70 {fuse}, C71 {done}, C20 {place}, health {hp:0.#}, at ({p.X:0},{p.Y:0},{p.Z:0})";
        }

        // null when a unit may be made right now
        public static string WhyNotNow()
        {
            long owner = Mem.Ptr(LockOwner);
            if (owner == 0 || !Mem.TryRead(owner + 0x30, out byte own) || !Mem.TryRead(LockFlag, out byte flag)) return "the unit list cannot be read";
            return own == 1 && flag == 0 ? null : $"the unit list is in an unusual state ({own}, {flag})";
        }

        // Makes one Mega Barrel Bomb of the hunter's at a place on the ground and fills in what the game's own placing fills in. Uses up
        // no item. 0 with the reason when it did not work. The barrel is ready one or two frames later.
        // Its number in the room (NetNumber, NetMode) stays 0: it is not one of the two barrels the other players' games know by number.
        public static long Create(long hunter, Vector3 feet, Vector3 direction, out string why)
        {
            why = null;
            if (!Mem.TryRead(hunter + HunterFloor, out int floor) || floor < 0 || floor > 15) { why = $"the hunter's floor number is {floor}"; return 0; }
            int place = ((delegate* unmanaged<long, int, int>)PlaceAt)(hunter, 0x80);
            if (place < 0 || place > 3) { why = $"the hunter's place is {place}"; return 0; }
            Mem.TryRead(hunter + HunterFlags, out uint hunterFlags);
            long b = ((delegate* unmanaged<int, int, long, long>)CreateAt)(MegaBarrel, floor, hunter);
            if (b == 0 || !Mem.TryRead(b, out long table) || table != BarrelTable) { why = "the game made no barrel"; return 0; }
            if (!Mem.TryRead(b + Hunter, out int wasPlace) || wasPlace != -1 || !Mem.TryRead(b + NetNumber, out int number) || number != 0
                || !Mem.TryRead(b + NetMode, out int mode) || mode != 0 || !Mem.TryRead(b + Flags, out uint flags))
                why = "the new barrel is not as expected";
            else if (!Mem.TryWrite(b + Position, new Vector4(feet, 0f)) || !Mem.TryWrite(b + Turn, Flight.Upright(direction)) || !Mem.TryWrite(b + Hunter, place)
                     || ((hunterFlags & 1) != 0 && !Mem.TryWrite(b + Flags, flags | PlacedBit)))
                why = "the new barrel could not be written";
            if (why == null) return b;
            Remove(b);
            return 0;
        }

        public static bool Move(long b, Vector3 foot, Quaternion turn) =>
            Finite(foot) && Mem.TryWrite(b + Position, foot) && Mem.TryWrite(b + Turn, turn);

        // From now on no attack can set it off, neither a monster's nor the hunter's next shot: the first thing the game's hit code asks is
        // this bit. The fuse does not need it.
        public static bool Protect(long b) => Mem.TryRead(b + Flags, out uint f) && Mem.TryWrite(b + Flags, f & ~HittableBit);

        // the game takes it away without a blast
        public static bool Remove(long b) =>
            Mem.TryRead(b, out long table) && table == BarrelTable && Mem.TryRead(b + Flags2, out uint f) && Mem.TryWrite(b + Flags2, f | RemoveBit);

        // The barrel's own update blows it up in the next frame. Call only while Look says Ready.
        public static bool LightFuse(long b) => Mem.TryWrite(b + Fuse, (byte)0);
        private static bool FuseLit(long b) => Mem.TryRead(b + Fuse, out byte f) && f == 0;

        // the second way, when the fuse did nothing
        public static bool BlowUp(long b)
        {
            if (BlowUpAt == 0 || (FuseLit(b) && !Mem.TryWrite(b + Fuse, (byte)1)) || Look(b) != BarrelLook.Ready) return false;
            ((delegate* unmanaged<long, void>)BlowUpAt)(b);
            return true;
        }

        // ---------- items ----------
        private static long SaveData(double now)
        {
            if (_saves == 0 && now >= _savesAgain)
            {
                _savesAgain = now + 5;
                try { _saves = FindSaves(); _saveSize = SaveSize(); } catch { _saves = 0; }
            }
            if (_saves == 0 || _saveSize < BoxAt + BoxSlots * 16) { _saves = 0; return 0; }
            if (!Mem.TryRead(_saves + 0xA0, out int slot) || slot < 0 || slot > 2) return 0;
            long first = Mem.Ptr(_saves + 0xA8);
            return first == 0 ? 0 : first + slot * _saveSize;
        }

        private static readonly byte[] Slots = new byte[BoxSlots * 16];

        // Mega Barrel Bombs in the item pouch or in the box, -1 when that cannot be read
        private static int Count(double now, int at, int slots, int most)
        {
            long save = SaveData(now);
            if (save == 0 || !Mem.TryReadBytes(save + at, Slots, slots * 16)) return -1;
            long table = BitConverter.ToInt64(Slots, 0);
            int sum = 0;
            for (int i = 0; i < slots; i++)
            {
                int id = BitConverter.ToInt32(Slots, i * 16 + 8), n = BitConverter.ToInt32(Slots, i * 16 + 12);
                if (table == 0 || BitConverter.ToInt64(Slots, i * 16) != table || id < 0 || id > 10000 || n < 0 || n > most) return -1;
                if (id == MegaBarrelItem) sum += n;
            }
            return sum;
        }

        public static int InPouch(double now) => Count(now, PouchAt, PouchSlots, 9999);
        public static int InBox(double now) => Count(now, BoxAt, BoxSlots, 9999);

        public static void TakeFromPouch(long hunter) => ((delegate* unmanaged<long, int, int, void>)UseItemAt)(hunter, MegaBarrelItem, 1);
        public static int TakeFromBox() => ((delegate* unmanaged<int, int, int, long, int>)GiveItemAt)(MegaBarrelItem, -1, 1, 0);
    }
}
