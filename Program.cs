using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace RpgSimulatorApp
{
    // ==========================================
    // 1. ВИНИТКИ
    // ==========================================
    public class GameException : Exception
    {
        public GameException(string message) : base(message) { }
    }

    // ==========================================
    // 2. ПАТЕРН STRATEGY (Стратегії атак)
    // ==========================================
    public interface IAttackStrategy
    {
        int CalculateDamage();
        string GetAttackName();
    }

    public class MeleeAttack : IAttackStrategy
    {
        private readonly int _baseDamage;
        public MeleeAttack(int baseDamage) => _baseDamage = baseDamage;
        public int CalculateDamage() => new Random().Next(_baseDamage - 2, _baseDamage + 5);
        public string GetAttackName() => "удар мечем";
    }

    public class MagicAttack : IAttackStrategy
    {
        private readonly int _spellPower;
        public MagicAttack(int spellPower) => _spellPower = spellPower;
        public int CalculateDamage() => new Random().Next(_spellPower, _spellPower + 10);
        public string GetAttackName() => "магічну кулю";
    }

    public class RangedAttack : IAttackStrategy
    {
        private readonly int _agility;
        public RangedAttack(int agility) => _agility = agility;
        // Лук має великий розкид шкоди (може нанести крит або майже нічого)
        public int CalculateDamage() => new Random().Next(_agility / 2, _agility * 2);
        public string GetAttackName() => "постріл з лука";
    }

    // ==========================================
    // 3. ПРЕДМЕТИ ТА GENERICS
    // ==========================================
    public abstract class Item
    {
        public string Name { get; set; }
        protected Item(string name) => Name = name;
    }

    public class Potion : Item
    {
        public int HealAmount { get; set; }
        public Potion(string name, int healAmount) : base(name) => HealAmount = healAmount;
    }

    public class Scroll : Item
    {
        public int DamageAmount { get; set; }
        public Scroll(string name, int damageAmount) : base(name) => DamageAmount = damageAmount;
    }

    public class Inventory<T> where T : Item
    {
        private readonly List<T> _items = new List<T>();
        public void Add(T item) => _items.Add(item);
        public void Remove(T item) => _items.Remove(item);
        public int Count => _items.Count;
        public IReadOnlyList<T> GetAllItems() => _items.AsReadOnly();

        // LINQ: Пошук предметів за типом
        public Potion GetFirstPotion() => _items.OfType<Potion>().FirstOrDefault();
        public Scroll GetFirstScroll() => _items.OfType<Scroll>().FirstOrDefault();
    }

    // ==========================================
    // 4. ДОМЕННА МОДЕЛЬ
    // ==========================================
    public abstract class Character
    {
        public string Name { get; protected set; }
        public int MaxHealth { get; protected set; }
        private int _health;

        public int Health
        {
            get => _health;
            protected set => _health = Math.Clamp(value, 0, MaxHealth);
        }

        public bool IsDead => Health <= 0;
        public IAttackStrategy AttackStrategy { get; set; }
        public event Action<string> OnLogAction;

        protected Character(string name, int maxHealth, IAttackStrategy strategy)
        {
            Name = name;
            MaxHealth = maxHealth;
            Health = maxHealth;
            AttackStrategy = strategy;
        }

        public virtual void TakeDamage(int amount)
        {
            Health -= amount;
            Log($"{Name} отримує {amount} шкоди. Залишилось ХП: {Health}");
        }

        public int PerformAttack()
        {
            int damage = AttackStrategy.CalculateDamage();
            Log($"{Name} використовує {AttackStrategy.GetAttackName()}...");
            return damage;
        }

        protected void Log(string msg) => OnLogAction?.Invoke(msg);
    }

    public class Hero : Character
    {
        public int Level { get; private set; }
        public int Experience { get; private set; }
        public Inventory<Item> Inventory { get; private set; }

        public int ExpToNextLevel => Level * 100;

        public Hero(string name, int level = 1, int health = 100, int exp = 0) 
            : base(name, 100 + (level - 1) * 20, new MeleeAttack(15 + (level - 1) * 5))
        {
            Level = level;
            Health = health;
            Experience = exp;
            Inventory = new Inventory<Item>();
        }

        public void GainExperience(int amount)
        {
            Experience += amount;
            Log($"Ви отримали {amount} XP. (Всього: {Experience}/{ExpToNextLevel})");
            
            if (Experience >= ExpToNextLevel)
            {
                Experience -= ExpToNextLevel;
                Level++;
                MaxHealth += 20;
                Health = MaxHealth; // Повне лікування при новому рівні
                AttackStrategy = new MeleeAttack(15 + (Level - 1) * 5); // Посилення атаки
                Log($"*** ВІТАЄМО! Ви досягли {Level} рівня! ХП повністю відновлено. ***");
            }
        }

        public void Heal()
        {
            var pot = Inventory.GetFirstPotion();
            if (pot != null)
            {
                Health += pot.HealAmount;
                Inventory.Remove(pot);
                Log($"{Name} випив {pot.Name} і відновив {pot.HealAmount} ХП!");
            }
            else Log("Зілля лікування відсутні!");
        }
    }

    public class Monster : Character
    {
        public int XpReward { get; private set; }
        public Monster(string name, int hp, IAttackStrategy strategy, int xpReward) 
            : base(name, hp, strategy) 
        {
            XpReward = xpReward;
        }
    }

    // ==========================================
    // 5. ПАТЕРН FACTORY
    // ==========================================
    public static class EnemyFactory
    {
        public static Monster Create(int heroLevel)
        {
            var rand = new Random();
            
            // Кожні 5 рівнів з'являється бос
            if (heroLevel % 5 == 0 && rand.Next(0, 2) == 0)
            {
                return new Monster("ДРАКОН (БОС)", 150 + heroLevel * 10, new MagicAttack(25 + heroLevel), 300);
            }

            int roll = rand.Next(0, 3);
            return roll switch
            {
                0 => new Monster("Гоблін-крадій", 40 + heroLevel * 5, new MeleeAttack(10 + heroLevel), 30 + heroLevel * 10),
                1 => new Monster("Маг-скелет", 30 + heroLevel * 5, new MagicAttack(12 + heroLevel), 40 + heroLevel * 10),
                _ => new Monster("Лісовий розбійник", 35 + heroLevel * 5, new RangedAttack(15 + heroLevel), 35 + heroLevel * 10)
            };
        }
    }

    // ==========================================
    // 6. СЕРІАЛІЗАЦІЯ
    // ==========================================
    public class HeroSaveData 
    { 
        public string Name { get; set; } 
        public int Level { get; set; } 
        public int Health { get; set; } 
        public int Experience { get; set; } 
    }

    public static class SaveManager
    {
        private const string Path = "savegame.json";
        
        public static void Save(Hero h)
        {
            var data = new HeroSaveData { Name = h.Name, Level = h.Level, Health = h.Health, Experience = h.Experience };
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(Path, JsonSerializer.Serialize(data, options));
        }

        public static Hero Load()
        {
            if (!File.Exists(Path)) throw new GameException("Файл збереження відсутній!");
            var data = JsonSerializer.Deserialize<HeroSaveData>(File.ReadAllText(Path));
            return new Hero(data.Name, data.Level, data.Health, data.Experience);
        }
    }

    // ==========================================
    // 7. ГОЛОВНА ЛОГІКА ПРОГРАМИ
    // ==========================================
    class Program
    {
        static void Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.InputEncoding = System.Text.Encoding.UTF8;
            Hero player = null;

            Console.WriteLine("=====================================");
            Console.WriteLine("        RPG SIMULATOR 2026           ");
            Console.WriteLine("=====================================");

            while (player == null)
            {
                Console.Write("\n1. Нова гра\n2. Завантажити\nВиберіть дію: ");
                try
                {
                    string res = Console.ReadLine();
                    if (res == "1") 
                    { 
                        Console.Write("Введіть ім'я героя: "); 
                        string name = Console.ReadLine();
                        player = new Hero(string.IsNullOrWhiteSpace(name) ? "Герой" : name); 
                        
                        // Стартовий набір
                        player.Inventory.Add(new Potion("Мале зілля лікування", 40));
                        player.Inventory.Add(new Potion("Мале зілля лікування", 40));
                        player.Inventory.Add(new Scroll("Сувій Вогняної кулі", 50));
                    }
                    else if (res == "2") 
                    {
                        player = SaveManager.Load();
                        Console.WriteLine("Гру успішно завантажено!");
                    }
                    else Console.WriteLine("Невірний вибір.");
                }
                catch (Exception ex) { Console.WriteLine($"Помилка: {ex.Message}"); }
            }

            player.OnLogAction += (msg) => Console.WriteLine($"[ГЕРОЙ]: {msg}");

            while (!player.IsDead)
            {
                Console.WriteLine($"\n--- {player.Name} | Рівень: {player.Level} | ХП: {player.Health}/{player.MaxHealth} | XP: {player.Experience}/{player.ExpToNextLevel} ---");
                Console.WriteLine("1. Шукати ворогів (Бій)\n2. Інвентар та Лікування\n3. Зберегти гру\n4. Вийти");
                Console.Write("Дія: ");
                string cmd = Console.ReadLine();

                switch (cmd)
                {
                    case "1": StartBattle(player); break;
                    case "2": ShowInventory(player); break;
                    case "3": 
                        SaveManager.Save(player); 
                        Console.WriteLine("Гру збережено!"); 
                        break;
                    case "4": Environment.Exit(0); break;
                    default: Console.WriteLine("Невідома команда."); break;
                }
            }
            Console.WriteLine("\nГРУ ЗАКІНЧЕНО. Ваш герой загинув.");
        }

        static void ShowInventory(Hero player)
        {
            Console.WriteLine("\n=== ІНВЕНТАР ===");
            var items = player.Inventory.GetAllItems();
            if (items.Count == 0) 
            {
                Console.WriteLine("Інвентар порожній.");
                return;
            }

            // LINQ: Групування предметів
            var groupedItems = items.GroupBy(i => i.GetType().Name);
            foreach (var group in groupedItems)
            {
                Console.WriteLine($"{group.Key}s: {group.Count()} шт.");
            }

            Console.WriteLine("\n1. Випити зілля\n2. Назад");
            if (Console.ReadLine() == "1") player.Heal();
        }

        static void StartBattle(Hero p)
        {
            var monster = EnemyFactory.Create(p.Level);
            monster.OnLogAction += (msg) => Console.WriteLine($"[БІЙ]: {msg}");
            Console.WriteLine($"\n!!! ВАС АТАКУЄ {monster.Name.ToUpper()} (ХП: {monster.Health}) !!!");

            while (!p.IsDead && !monster.IsDead)
            {
                Console.WriteLine("\n1. Атакувати | 2. Використати сувій | 3. Втекти");
                string action = Console.ReadLine();

                if (action == "1")
                {
                    monster.TakeDamage(p.PerformAttack());
                }
                else if (action == "2")
                {
                    var scroll = p.Inventory.GetFirstScroll();
                    if (scroll != null)
                    {
                        Console.WriteLine($"[БІЙ]: {p.Name} читає {scroll.Name}!");
                        monster.TakeDamage(scroll.DamageAmount);
                        p.Inventory.Remove(scroll);
                    }
                    else
                    {
                        Console.WriteLine("У вас немає сувоїв! Ви втрачаєте хід.");
                    }
                }
                else if (action == "3")
                {
                    if (new Random().Next(0, 100) > 50)
                    {
                        Console.WriteLine("Ви успішно втекли!");
                        return; // Завершуємо бій
                    }
                    Console.WriteLine("Втекти не вдалося!");
                }
                else continue;

                if (!monster.IsDead) 
                {
                    Thread.Sleep(500);
                    p.TakeDamage(monster.PerformAttack());
                }
            }

            if (!p.IsDead) 
            { 
                Console.WriteLine($"\nПеремога! Ворог {monster.Name} повалений."); 
                p.GainExperience(monster.XpReward);
                
                // Генерація луту
                int lootRoll = new Random().Next(0, 100);
                if (lootRoll < 40)
                {
                    Console.WriteLine("З ворога випало Зілля лікування!");
                    p.Inventory.Add(new Potion("Зілля лікування", 40));
                }
                else if (lootRoll > 80)
                {
                    Console.WriteLine("Ви знайшли Сувій Вогняної кулі!");
                    p.Inventory.Add(new Scroll("Сувій Вогняної кулі", 50));
                }
            }
        }
    }
}