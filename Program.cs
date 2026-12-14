using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Налаштування кодування для коректного відображення кирилиці
Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

// 1. Запуск вбудованих тестів перед стартом програми
CinemaTests.RunAll();

// 2. Запуск основного додатку з логером у файл та консоль
ILogger logger = new CompositeLogger(new ConsoleLogger(), new FileLogger("cinema_log.txt"));
Cinema cinema = new Cinema(logger);
cinema.Run();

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

