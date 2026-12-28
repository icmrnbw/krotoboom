namespace Krotoboom.Core
{
    public enum WeaponType
    {
        Rocket = 0, Grenade = 1, Skip = 2, Dynamite = 3, Airstrike = 4, MegaBomb = 5, AirMissile = 6, Blaster = 7, Cluster = 8,
        Bomblet = 9, Molotov = 10, Drill = 11, Orbital = 12, Dig = 13,
        Rifle = 14, MachineGun = 15, Shotgun = 16, AntiTank = 17, Flamethrower = 18, Tesla = 19, Mortar = 20, Salvo = 21, Homing = 22,
        Harpoon = 23, Cannonball = 24, Sticky = 25, Gas = 26, Vacuum = 27, Mine = 28, Rat = 29, Club = 30, Napalm = 31, Barrage = 32, Slab = 33,
        // Things that fly but are not picked from the menu.
        NapalmTank = 34, Shell = 35, Flame = 36,
        // A tool, like the shovel.
        Teleport = 37,
        Acid = 38, AcidRain = 39, AcidBarrel = 40,
        // The cure for acid: soda foam. Does not end the turn, two charges per team.
        Soda = 41, Foam = 42,
        // Building foam: bubbles that swell, stick together and harden.
        FoamGun = 43, FoamBlob = 44,
        // Sent by the place itself: a volcano or the sky.
        LavaBomb = 45, Meteor = 46,
        // The great bomb that goes up into the sky, and the burning pieces that rain from it.
        Nuke = 47, Cinder = 48,
        // One more fighter, made of iron: he comes in a crate, and only now and then.
        Cyborg = 49,
        // A huge hook on a cable that moles can walk on. Does not end the turn, three charges per team.
        Grapnel = 50,
    }

    /// <summary>How the player uses a weapon.</summary>
    public enum WeaponUse : byte
    {
        Throw,      // pull back from the mole: angle and power, flies in an arc
        Straight,   // pull back from the mole: angle only
        Place,      // tap the mole
        Target,     // tap the map
    }

    /// <summary>Everything that makes one weapon different from another.</summary>
    public sealed class WeaponDef
    {
        public string Name = "?", Hint = "";
        public WeaponUse Use = WeaponUse.Throw;
        public int Radius = 60, Damage = 50;
        public float BlockPower = 2f;       // damage to building blocks relative to damage to moles
        public float StoneFactor = 0.6f;    // how much of the radius also eats stone (pillars, foundations)
        public float Speed0 = 100f, Speed1 = 860f; // launch speed = Speed0 + power * Speed1
        public bool Windy, Impact;          // drifts with the wind; goes off when it touches something
        public float Gravity = 1f, Size = 2f;
        public int Shots = 1;               // a burst: how many, how often, how scattered
        public float Interval, SpreadAngle, SpreadPower;
        public float Reach = 320f;          // length of the aiming line for straight weapons
        public bool Up;                     // goes up into the sky and nowhere else
    }

    /// <summary>Weapon tuning in one place.</summary>
    public static class Weapons
    {
        static readonly WeaponDef[] Defs = Build();
        static readonly WeaponDef Unknown = new WeaponDef();

        /// <summary>All weapons in menu order.</summary>
        public static readonly WeaponType[] Arsenal =
        {
            WeaponType.Rocket, WeaponType.Mortar, WeaponType.Salvo, WeaponType.Homing, WeaponType.Drill, WeaponType.Harpoon, WeaponType.Cannonball, WeaponType.MegaBomb, WeaponType.Nuke,
            WeaponType.Rifle, WeaponType.MachineGun, WeaponType.Shotgun, WeaponType.AntiTank, WeaponType.Flamethrower, WeaponType.Blaster, WeaponType.Tesla, WeaponType.Club,
            WeaponType.Grenade, WeaponType.Cluster, WeaponType.Molotov, WeaponType.Acid, WeaponType.Sticky, WeaponType.Gas, WeaponType.Vacuum, WeaponType.FoamGun,
            WeaponType.Dynamite, WeaponType.Mine, WeaponType.Rat, WeaponType.Airstrike, WeaponType.Napalm, WeaponType.AcidRain, WeaponType.Barrage, WeaponType.Slab, WeaponType.Orbital,
        };

        static WeaponDef[] Build()
        {
            var d = new WeaponDef[51];
            void Set(WeaponType t, WeaponDef v) => d[(int)t] = v;
            const WeaponUse S = WeaponUse.Straight, P = WeaponUse.Place, T = WeaponUse.Target;

            // --- launchers ---
            Set(WeaponType.Rocket, new WeaponDef { Name = "Гранатомёт", Hint = "Ракету сносит ветром", BlockPower = 2.2f, Speed0 = 120, Speed1 = 930, Windy = true, Impact = true });
            Set(WeaponType.Mortar, new WeaponDef { Name = "Миномёт", Hint = "Три мины подряд, ложатся рядом", Radius = 44, Damage = 30, Impact = true, Shots = 3, Interval = 0.38f, SpreadAngle = 0.03f, SpreadPower = 0.035f });
            Set(WeaponType.Salvo, new WeaponDef { Name = "Катюша", Hint = "Восемь малых ракет веером, их сносит ветром", Radius = 32, Damage = 17, BlockPower = 1.7f, Speed0 = 120, Speed1 = 930, Windy = true, Impact = true, Shots = 8, Interval = 0.11f, SpreadAngle = 0.055f, SpreadPower = 0.06f });
            Set(WeaponType.Homing, new WeaponDef { Name = "Ракета-ищейка", Hint = "Сама находит ближайшего врага", Radius = 50, Damage = 42, Speed0 = 160, Speed1 = 500, Impact = true });
            Set(WeaponType.Drill, new WeaponDef { Name = "Ракета-бур", Hint = "Вгрызается в стену и взрывается внутри", Radius = 50, Damage = 45, BlockPower = 2.6f, StoneFactor = 0.8f, Speed0 = 120, Speed1 = 930 });
            Set(WeaponType.Harpoon, new WeaponDef { Name = "Гарпун", Hint = "Дёргает врага или стену к вам", Radius = 0, Damage = 25, Speed0 = 450, Speed1 = 800, Gravity = 0.35f, Impact = true });
            Set(WeaponType.Cannonball, new WeaponDef { Name = "Чугунное ядро", Hint = "Проламывает дерево и кирпич, катится дальше", Radius = 10, Damage = 45, Speed0 = 140, Speed1 = 1000, Size = 7f });
            Set(WeaponType.MegaBomb, new WeaponDef { Name = "Мегабомба", Hint = "Сносит башню. Отойдите подальше", Radius = 300, Damage = 70, BlockPower = 14f, StoneFactor = 1f, Speed0 = 120, Speed1 = 930, Size = 7f });

            Set(WeaponType.Nuke, new WeaponDef { Name = "Ядрёна бомба", Hint = "Летит только в небо. Погасит солнце, и на всех прольётся огненный дождь", Use = S, Up = true, Radius = 0, Damage = 0, Speed0 = 170, Speed1 = 0, Gravity = 0, Size = 6f });

            // --- guns ---
            Set(WeaponType.Rifle, new WeaponDef { Name = "Винтовка", Hint = "Точный выстрел, пробивает дерево и стекло", Use = S, Radius = 0, Damage = 30 });
            Set(WeaponType.MachineGun, new WeaponDef { Name = "Пулемёт", Hint = "Длинная очередь, пули разлетаются", Use = S, Radius = 0, Damage = 3, Shots = 14, Interval = 0.07f, SpreadAngle = 0.035f });
            Set(WeaponType.Shotgun, new WeaponDef { Name = "Обрез", Hint = "Вблизи сбивает с ног, вдаль не достаёт", Use = S, Radius = 0, Damage = 5, SpreadAngle = 0.15f, Reach = 220f });
            Set(WeaponType.AntiTank, new WeaponDef { Name = "Бронебойка", Hint = "Бьёт насквозь и крошит бетон, сильная отдача", Use = S, Radius = 0, Damage = 48 });
            Set(WeaponType.Flamethrower, new WeaponDef { Name = "Огнемёт", Hint = "Бьёт недалеко, поджигает дерево и солому", Use = S, Radius = 0, Damage = 2, Shots = 28, Interval = 0.04f, SpreadAngle = 0.09f, Reach = 210f });
            Set(WeaponType.Blaster, new WeaponDef { Name = "Бластер", Hint = "Луч легко прожигает дерево, бетон с трудом", Use = S, Radius = 0, Damage = 40 });
            Set(WeaponType.Tesla, new WeaponDef { Name = "Молниемёт", Hint = "Разряд проходит сквозь стены и прыгает по кротам", Use = S, Radius = 0, Damage = 36, Reach = 300f });
            Set(WeaponType.Club, new WeaponDef { Name = "Окопная дубина", Hint = "Подойдите вплотную и отправьте в полёт врага или бочку с порохом", Use = S, Radius = 0, Damage = 34, Reach = 60f });

            // --- thrown ---
            Set(WeaponType.Grenade, new WeaponDef { Name = "Граната", Hint = "Скачет, взрывается по таймеру", Radius = 55, Damage = 45, Size = 4f });
            Set(WeaponType.Cluster, new WeaponDef { Name = "Кассетная бомба", Hint = "Разлетается на пять бомб", Radius = 40, Damage = 22, BlockPower = 1.8f, Impact = true });
            Set(WeaponType.Molotov, new WeaponDef { Name = "Коктейль Молотова", Hint = "Поджигает землю, дерево и солому", Radius = 22, Damage = 8, BlockPower = 0.5f, Impact = true });
            Set(WeaponType.Acid, new WeaponDef { Name = "Колба с кислотой", Hint = "Разъедает бетон и сталь ещё пару ходов. Слабый бросок выльет её под ноги", Radius = 0, Damage = 8, Speed0 = 60, Speed1 = 900, Impact = true });
            Set(WeaponType.Sticky, new WeaponDef { Name = "Липкая бомба", Hint = "Липнет к стенам и кротам, взрыв через 2 секунды", Radius = 72, Damage = 55, BlockPower = 3.4f, Size = 4f });
            Set(WeaponType.Gas, new WeaponDef { Name = "Газовая граната", Hint = "Ядовитое облако, его несёт ветром", Radius = 16, Damage = 4, BlockPower = 0.2f, Impact = true, Size = 3f });
            Set(WeaponType.Vacuum, new WeaponDef { Name = "Вакуумная бомба", Hint = "Стягивает к себе стены и кротов, потом взрыв", Radius = 62, Damage = 40, Impact = true, Size = 4f });

            Set(WeaponType.FoamGun, new WeaponDef { Name = "Монтажная пена", Hint = "Липнет и твердеет: укрытие, заплатка или мост. Пока льётся, ведите пальцем", Radius = 0, Damage = 0, Speed0 = 90, Speed1 = 640, Impact = true, Shots = 30, Interval = 0.085f, SpreadAngle = 0.035f, SpreadPower = 0.045f });

            // --- placed ---
            Set(WeaponType.Dynamite, new WeaponDef { Name = "Динамит", Hint = "Нажмите на крота, чтобы поставить, и бегите", Use = P, Radius = 95, Damage = 75, BlockPower = 3.5f, StoneFactor = 0.85f, Speed0 = 0, Speed1 = 0, Size = 4f });
            Set(WeaponType.Mine, new WeaponDef { Name = "Мина", Hint = "Нажмите на крота. Ждёт того, кто подойдёт", Use = P, Radius = 62, Damage = 52, BlockPower = 2.6f });
            Set(WeaponType.Rat, new WeaponDef { Name = "Крыса-подрывник", Hint = "Нажмите на крота. Крыса бежит вперёд с динамитом", Use = P, Radius = 66, Damage = 52, BlockPower = 3f });

            // --- from the sky ---
            Set(WeaponType.Airstrike, new WeaponDef { Name = "Авиаудар", Hint = "Нажмите на карту, куда бить", Use = T });
            Set(WeaponType.Napalm, new WeaponDef { Name = "Напалм", Hint = "Нажмите на карту: полоса огня", Use = T });
            Set(WeaponType.AcidRain, new WeaponDef { Name = "Бочки с кислотой", Hint = "Нажмите на карту: самолёт сбросит кислоту на башню", Use = T });
            Set(WeaponType.Barrage, new WeaponDef { Name = "Артобстрел", Hint = "Нажмите на карту: десять снарядов вразброс", Use = T });
            Set(WeaponType.Slab, new WeaponDef { Name = "Бетонная плита", Hint = "Нажмите на карту: плита проломит этажи", Use = T });
            Set(WeaponType.Orbital, new WeaponDef { Name = "Орбитальный лазер", Hint = "Нажмите на карту: луч ударит с орбиты", Use = T });

            Set(WeaponType.Dig, new WeaponDef { Name = "Лопата", Hint = "Тяните от крота, куда копать. Ход не кончается", Use = S, Radius = 0, Damage = 0, Reach = 120f });
            Set(WeaponType.Teleport, new WeaponDef { Name = "Телепорт", Hint = "Нажмите на карту: крот окажется там, ход закончится", Use = T, Radius = 0, Damage = 0 });
            Set(WeaponType.Soda, new WeaponDef { Name = "Содомёт", Hint = "Пена гасит кислоту и огонь. Ход не кончается, но зарядов всего два", Use = S, Radius = 0, Damage = 0, Shots = 26, Interval = 0.045f, SpreadAngle = 0.13f, Reach = 190f });
            Set(WeaponType.Grapnel, new WeaponDef { Name = "Крюк-кошка", Hint = "Вонзается в стену, и по тросу можно перейти. Ход не кончается", Use = S, Radius = 0, Damage = 15, Gravity = 0, Speed0 = World.HookSpeed, Speed1 = 0, Reach = World.HookReach, Size = 4f });
            Set(WeaponType.Cyborg, new WeaponDef { Name = "Киборг", Hint = "Нажмите, где ему стоять. Ход не кончится, но уйти он не сможет", Use = T, Radius = 0, Damage = 0 });
            Set(WeaponType.Skip, new WeaponDef { Name = "Пропустить", Use = P });

            // --- parts of the above ---
            Set(WeaponType.AirMissile, new WeaponDef { Name = "Бомба", Radius = 48, Damage = 30, Windy = true, Impact = true });
            Set(WeaponType.Bomblet, new WeaponDef { Name = "Бомбочка", Radius = 30, Damage = 18, BlockPower = 1.6f, Impact = true });
            Set(WeaponType.NapalmTank, new WeaponDef { Name = "Бак с напалмом", Radius = 26, Damage = 12, BlockPower = 0.8f, Windy = true, Impact = true });
            Set(WeaponType.AcidBarrel, new WeaponDef { Name = "Бочка", Radius = 0, Damage = 8, Windy = true, Impact = true, Size = 4f });
            Set(WeaponType.Foam, new WeaponDef { Name = "Пена", Radius = 0, Damage = 0, Gravity = 0.45f, Speed0 = 330, Speed1 = 120, Impact = true });
            Set(WeaponType.FoamBlob, new WeaponDef { Name = "Пузырь пены", Radius = 0, Damage = 0, Speed0 = 90, Speed1 = 640, Impact = true, Size = 4f });
            Set(WeaponType.LavaBomb, new WeaponDef { Name = "Вулканическая бомба", Radius = 46, Damage = 26, BlockPower = 2f, Impact = true, Size = 5f });
            Set(WeaponType.Meteor, new WeaponDef { Name = "Метеорит", Radius = 58, Damage = 34, BlockPower = 2.4f, StoneFactor = .8f, Gravity = 0.15f, Impact = true, Size = 5f });
            Set(WeaponType.Cinder, new WeaponDef { Name = "Огненный дождь", Radius = 28, Damage = 18, BlockPower = 1.2f, StoneFactor = .5f, Gravity = 0.35f, Impact = true, Size = 3f });
            Set(WeaponType.Shell, new WeaponDef { Name = "Снаряд", Radius = 42, Damage = 26, BlockPower = 2.2f, Impact = true });
            Set(WeaponType.Flame, new WeaponDef { Name = "Пламя", Radius = 0, Damage = 2, Gravity = 0.3f, Speed0 = 430, Speed1 = 0, Impact = true });
            return d;
        }

        public static WeaponDef Def(WeaponType t) => Defs[(int)t] ?? Unknown;
        public static string Name(WeaponType t) => Def(t).Name;
        public static int Radius(WeaponType t) => Def(t).Radius;
        public static int Damage(WeaponType t) => Def(t).Damage;
        /// <summary>Launch speed for a power 0..1.</summary>
        public static float Speed(WeaponType t, float power) => Def(t).Speed0 + power * Def(t).Speed1;
        public static float StoneFactor(WeaponType t) => Def(t).StoneFactor;
        public static float BlockPower(WeaponType t) => Def(t).BlockPower;
        public static bool Windy(WeaponType t) => Def(t).Windy;
        public static bool ExplodesOnImpact(WeaponType t) => Def(t).Impact;
        public static bool Aimed(WeaponType t) => Def(t).Use is WeaponUse.Throw or WeaponUse.Straight;
        /// <summary>Weapons that go straight (no arc) and ignore the power of the pull.</summary>
        public static bool Straight(WeaponType t) => Def(t).Use == WeaponUse.Straight;
        /// <summary>Chosen by tapping the map instead of aiming from the mole.</summary>
        public static bool Targeted(WeaponType t) => Def(t).Use == WeaponUse.Target;
        /// <summary>Fired into the sky and nowhere else.</summary>
        public static bool Upward(WeaponType t) => Def(t).Up;
        /// <summary>Put down at the mole's feet by tapping it.</summary>
        public static bool Placed(WeaponType t) => Def(t).Use == WeaponUse.Place;
    }
}
