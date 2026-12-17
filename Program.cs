using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

// 1. Запуск вбудованих тестів перед стартом сервера
CinemaTests.RunAll();

// 2. Ініціалізація логера та даних кінотеатру
ILogger logger = new CompositeLogger(new ConsoleLogger(), new FileLogger("cinema_log.txt"));
Cinema cinema = new Cinema(logger);

// 3. Налаштування веб-сервера
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Вмикаємо роздачу index.html із папки wwwroot
app.UseDefaultFiles();
app.UseStaticFiles();

// API: GET — отримати список сеансів
app.MapGet("/api/screenings", () =>
{
    var list = cinema.GetScreenings().Select(s => new
    {
        movieTitle = s.Movie.Title,
        time = s.Time,
        hallNumber = s.Hall.Number,
        availableSeats = s.Hall.Capacity - s.Tickets.Count
    });
    return Results.Ok(list);
});

// API: POST — купити квиток
app.MapPost("/api/buy", (BuyRequest req) =>
{
    try
    {
        var screenings = cinema.GetScreenings();
        if (req.ScreeningIndex < 0 || req.ScreeningIndex >= screenings.Count)
            return Results.BadRequest(new { error = "Неправильний номер сеансу." });

        Customer customer = new Customer(req.CustomerName);
        Ticket ticket = screenings[req.ScreeningIndex].SellTicket(customer);

        return Results.Ok(new
        {
            type = ticket is VipTicket ? "VIP" : "Standard",
            movieTitle = ticket.MovieTitle,
            time = ticket.Time,
            hallNumber = ticket.HallNumber,
            seatNumber = ticket.SeatNumber,
            customerName = ticket.Customer.Name,
            bonus = ticket is VipTicket vip ? vip.Bonus : null
        });
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (SoldOutException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.Run();

#region Interfaces (Інтерфейси)

public interface IPrintable
{
    void ShowInfo();
}

public interface ILogger
{
    void LogInfo(string message);
    void LogWarning(string message);
    void LogError(string message, Exception? ex = null);
}

public interface ITicketSeller
{
    Ticket SellTicket(Customer customer);
}

#endregion

#region Exceptions (Власні винятки)

public class SoldOutException : Exception
{
    public SoldOutException(string message) : base(message) { }
}

#endregion

#region Logging (Логування)

public class ConsoleLogger : ILogger
{
    public void LogInfo(string message)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"[LOG INFO {DateTime.Now:HH:mm:ss}] {message}");
        Console.ResetColor();
    }

    public void LogWarning(string message)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"[LOG WARN {DateTime.Now:HH:mm:ss}] {message}");
        Console.ResetColor();
    }

    public void LogError(string message, Exception? ex = null)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"[LOG ERROR {DateTime.Now:HH:mm:ss}] {message} {(ex != null ? $"| Деталі: {ex.Message}" : "")}");
        Console.ResetColor();
    }
}

public class FileLogger : ILogger
{
    private readonly string _filePath;

    public FileLogger(string filePath)
    {
        _filePath = filePath;
    }

    public void LogInfo(string message) => WriteToFile("INFO", message);
    public void LogWarning(string message) => WriteToFile("WARN", message);
    public void LogError(string message, Exception? ex = null) =>
        WriteToFile("ERROR", $"{message} {(ex != null ? $"| {ex.GetType().Name}: {ex.Message}" : "")}");

    private void WriteToFile(string level, string message)
    {
        try
        {
            string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}{Environment.NewLine}";
            File.AppendAllText(_filePath, logLine, Encoding.UTF8);
        }
        catch
        {
            // Ігноруємо помилки запису у файл, щоб не зупинити роботу програми
        }
    }
}

public class CompositeLogger : ILogger
{
    private readonly ILogger[] _loggers;
    public CompositeLogger(params ILogger[] loggers) => _loggers = loggers;

    public void LogInfo(string message) { foreach (var l in _loggers) l.LogInfo(message); }
    public void LogWarning(string message) { foreach (var l in _loggers) l.LogWarning(message); }
    public void LogError(string message, Exception? ex = null) { foreach (var l in _loggers) l.LogError(message, ex); }
}

#endregion

#region Domain Models (Моделі даних)

public class Movie : IPrintable
{
    public string Title { get; }
    public string Genre { get; }
    public int Duration { get; }

    public Movie(string title, string genre, int duration)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Назва фільму не може бути порожньою.", nameof(title));
        if (duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(duration), "Тривалість фільму має бути більшою за 0.");

        Title = title;
        Genre = genre;
        Duration = duration;
    }

    public void ShowInfo()
    {
        Console.WriteLine($"{Title} | Жанр: {Genre} | Тривалість: {Duration} хв.");
    }
}

public class CinemaHall
{
    public int Number { get; }
    public int Capacity { get; }

    public CinemaHall(int number, int capacity)
    {
        if (number <= 0)
            throw new ArgumentOutOfRangeException(nameof(number), "Номер залу має бути додатним.");
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Місткість залу має бути більшою за 0.");

        Number = number;
        Capacity = capacity;
    }
}

public class Customer
{
    public string Name { get; }

    public Customer(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Ім'я покупця не може бути порожнім.", nameof(name));

        Name = name.Trim();
    }
}

public class Ticket : IPrintable
{
    public string MovieTitle { get; protected set; }
    public int HallNumber { get; protected set; }
    public int SeatNumber { get; protected set; }
    public string Time { get; protected set; }
    public Customer Customer { get; protected set; }

    public Ticket(string movieTitle, int hallNumber, int seatNumber, string time, Customer customer)
    {
        MovieTitle = movieTitle;
        HallNumber = hallNumber;
        SeatNumber = seatNumber;
        Time = time;
        Customer = customer ?? throw new ArgumentNullException(nameof(customer));
    }

    public virtual void ShowInfo()
    {
        Console.WriteLine("--- Ваш квиток ---");
        Console.WriteLine($"Фільм: {MovieTitle}");
        Console.WriteLine($"Час: {Time}");
        Console.WriteLine($"Зал: {HallNumber}");
        Console.WriteLine($"Місце: {SeatNumber}");
        Console.WriteLine($"Покупець: {Customer.Name}");
    }
}

public class VipTicket : Ticket
{
    public string Bonus { get; }

    public VipTicket(string movieTitle, int hallNumber, int seatNumber,
        string time, Customer customer, string bonus)
        : base(movieTitle, hallNumber, seatNumber, time, customer)
    {
        Bonus = bonus;
    }

    public override void ShowInfo()
    {
        Console.WriteLine("--- Ваш VIP-квиток ---");
        Console.WriteLine($"Фільм: {MovieTitle}");
        Console.WriteLine($"Час: {Time}");
        Console.WriteLine($"Зал: {HallNumber}");
        Console.WriteLine($"Місце: {SeatNumber}");
        Console.WriteLine($"Покупець: {Customer.Name}");
        Console.WriteLine($"Бонус: {Bonus}");
    }
}

public class Screening : ITicketSeller
{
    private readonly ILogger _logger;

    public Movie Movie { get; }
    public CinemaHall Hall { get; }
    public string Time { get; }
    public List<Ticket> Tickets { get; }

    public Screening(Movie movie, CinemaHall hall, string time, ILogger logger)
    {
        Movie = movie ?? throw new ArgumentNullException(nameof(movie));
        Hall = hall ?? throw new ArgumentNullException(nameof(hall));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        if (string.IsNullOrWhiteSpace(time))
            throw new ArgumentException("Час сеансу не може бути порожнім.", nameof(time));

        Time = time;
        Tickets = new List<Ticket>();
    }

    public Ticket SellTicket(Customer customer)
    {
        if (customer == null)
            throw new ArgumentNullException(nameof(customer));

        if (Tickets.Count >= Hall.Capacity)
        {
            _logger.LogWarning($"Спроба купити квиток на заповнений сеанс '{Movie.Title}' ({Time}).");
            throw new SoldOutException($"На сеанс '{Movie.Title}' о {Time} усі квитки розпродано!");
        }

        int seat = Tickets.Count + 1;

        Ticket ticket = Hall.Number == 2
            ? new VipTicket(Movie.Title, Hall.Number, seat, Time, customer, "Безкоштовний попкорн")
            : new Ticket(Movie.Title, Hall.Number, seat, Time, customer);

        Tickets.Add(ticket);
        _logger.LogInfo($"Продано {(ticket is VipTicket ? "VIP-" : "")}квиток: Фільм '{Movie.Title}', Зал {Hall.Number}, Місце {seat}, Покупець '{customer.Name}'.");

        return ticket;
    }

    public void ShowInfo(int number)
    {
        Console.WriteLine(
            $"{number}. {Movie.Title} | Час: {Time} | " +
            $"Зал: {Hall.Number} | Вільних місць: {Hall.Capacity - Tickets.Count}");
    }
}

#endregion

#region Main Application (Головний клас)

public class Cinema
{
    private readonly List<Movie> _movies = new();
    private readonly List<Screening> _screenings = new();
    private readonly ILogger _logger;

    public Cinema(ILogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        InitializeData();
    }
public List<Screening> GetScreenings() => _screenings;
    private void InitializeData()
    {
        try
        {
            Movie movie1 = new("Аватар", "Фантастика", 162);
            Movie movie2 = new("Шрек", "Мультфільм", 90);
            Movie movie3 = new("Інтерстеллар", "Фантастика", 169);

            _movies.AddRange(new[] { movie1, movie2, movie3 });

            CinemaHall hall1 = new(1, 3);
            CinemaHall hall2 = new(2, 5);

            _screenings.Add(new Screening(movie1, hall1, "14:00", _logger));
            _screenings.Add(new Screening(movie2, hall2, "16:30", _logger));
            _screenings.Add(new Screening(movie3, hall1, "19:00", _logger));

            _logger.LogInfo("Дані кінотеатру успішно ініціалізовано.");
        }
        catch (Exception ex)
        {
            _logger.LogError("Критична помилка під час ініціалізації даних кінотеатру.", ex);
            throw;
        }
    }

    public void Run()
    {
        bool running = true;
        _logger.LogInfo("Додаток 'Кінотеатр' запущено.");

        while (running)
        {
            try
            {
                Console.WriteLine("\n=== КІНОТЕАТР ===");
                Console.WriteLine("1. Переглянути фільми");
                Console.WriteLine("2. Переглянути сеанси");
                Console.WriteLine("3. Купити квиток");
                Console.WriteLine("0. Вийти");
                Console.Write("Ваш вибір: ");

                string choice = Console.ReadLine() ?? "";

                switch (choice)
                {
                    case "1":
                        ShowMovies();
                        break;
                    case "2":
                        ShowScreenings();
                        break;
                    case "3":
                        BuyTicket();
                        break;
                    case "0":
                        running = false;
                        _logger.LogInfo("Користувач завершив роботу програми.");
                        Console.WriteLine("Дякуємо за відвідування!");
                        break;
                    default:
                        _logger.LogWarning($"Введено невірний пункт меню: '{choice}'");
                        Console.WriteLine("Неправильний пункт меню!");
                        break;
                }
            }
            catch (Exception ex)
            {
                // Глобальний перехоплювач, щоб програма не впала від непередбачуваної помилки
                _logger.LogError("Непередбачувана помилка в головному циклі.", ex);
                Console.WriteLine("Сталася системна помилка. Спробуйте ще раз.");
            }
        }
    }

    private void ShowMovies()
    {
        Console.WriteLine("\n=== СПИСОК ФІЛЬМІВ ===");
        foreach (IPrintable movie in _movies)
        {
            movie.ShowInfo();
        }
    }

    private void ShowScreenings()
    {
        Console.WriteLine("\n=== РОЗКЛАД СЕАНСІВ ===");
        for (int i = 0; i < _screenings.Count; i++)
        {
            _screenings[i].ShowInfo(i + 1);
        }
    }

    private void BuyTicket()
    {
        ShowScreenings();

        Console.Write("Введіть номер сеансу: ");
        if (!int.TryParse(Console.ReadLine(), out int number) ||
            number < 1 || number > _screenings.Count)
        {
            _logger.LogWarning("Введено некоректний номер сеансу при купівлі.");
            Console.WriteLine("Неправильний номер сеансу!");
            return;
        }

        Console.Write("Введіть ім'я покупця: ");
        string name = Console.ReadLine() ?? "";

        try
        {
            Customer customer = new(name);
            Ticket purchasedTicket = _screenings[number - 1].SellTicket(customer);Console.WriteLine("Квиток успішно придбано!");
            purchasedTicket.ShowInfo();
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning($"Помилка валідації даних покупця: {ex.Message}");
            Console.WriteLine($"Помилка: {ex.Message}");
        }
        catch (SoldOutException ex)
        {
            Console.WriteLine(ex.Message);
        }
    }
}

#endregion

#region Unit Tests (Тестування)

public static class CinemaTests
{
    // Тестовий заглушка-логер (Mock), щоб не засмічувати консоль під час тестів
    private class DummyLogger : ILogger
    {
        public List<string> Logs { get; } = new();
        public void LogInfo(string message) => Logs.Add($"INFO: {message}");
        public void LogWarning(string message) => Logs.Add($"WARN: {message}");
        public void LogError(string message, Exception? ex = null) => Logs.Add($"ERROR: {message}");
    }

    public static void RunAll()
    {
        Console.WriteLine("=== ЗАПУСК МОДУЛЬНИХ ТЕСТІВ ===");
        Test_SellStandardTicket_Success();
        Test_SellVipTicket_InHall2_Success();
        Test_SellTicket_WhenSoldOut_ThrowsException();
        Test_InvalidCustomerName_ThrowsException();
        Console.WriteLine("=== УСІ ТЕСТИ ПРОЙДЕНО УСПІШНО ===\n");
    }

    private static void Test_SellStandardTicket_Success()
    {
        var logger = new DummyLogger();
        var movie = new Movie("Тест Фільм", "Драма", 120);
        var hall = new CinemaHall(1, 10);
        var screening = new Screening(movie, hall, "12:00", logger);
        var customer = new Customer("Олександр");

        Ticket ticket = screening.SellTicket(customer);

        Assert(ticket != null, "Квиток має бути створений.");
        Assert(ticket is not VipTicket, "Для залу №1 має бути звичайний квиток.");
        Assert(ticket.SeatNumber == 1, "Перше місце має бути №1.");
        Assert(logger.Logs.Count == 1, "Має бути записаний 1 лог про продаж.");
    }

    private static void Test_SellVipTicket_InHall2_Success()
    {
        var logger = new DummyLogger();
        var movie = new Movie("Тест VIP", "Комедія", 100);
        var hall = new CinemaHall(2, 5); // Зал №2 -> VIP
        var screening = new Screening(movie, hall, "18:00", logger);
        var customer = new Customer("Марія");

        Ticket ticket = screening.SellTicket(customer);

        Assert(ticket is VipTicket, "Для залу №2 має видаватися VipTicket.");
        Assert(((VipTicket)ticket).Bonus == "Безкоштовний попкорн", "VIP-квиток має містити бонус.");
    }

    private static void Test_SellTicket_WhenSoldOut_ThrowsException()
    {
        var logger = new DummyLogger();
        var movie = new Movie("Аншлаг", "Бойовик", 110);
        var hall = new CinemaHall(1, 1); // Лише 1 місце
        var screening = new Screening(movie, hall, "20:00", logger);

        screening.SellTicket(new Customer("Перший"));

        bool exceptionThrown = false;
        try
        {
            screening.SellTicket(new Customer("Другий")); // Має викликати виняток
        }
        catch (SoldOutException)
        {
            exceptionThrown = true;
        }

        Assert(exceptionThrown, "При спробі купити квиток у заповнений зал має виникати SoldOutException.");
    }

    private static void Test_InvalidCustomerName_ThrowsException()
    {
        bool exceptionThrown = false;
        try
        {
            var customer = new Customer("   ");
        }
        catch (ArgumentException)
        {
            exceptionThrown = true;
        }

        Assert(exceptionThrown, "Порожнє ім'я покупця має викликати ArgumentException.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception($"[TEST FAILED]: {message}");
        }
    }
}

#endregion

public record BuyRequest(int ScreeningIndex, string CustomerName);
