using System;
using System.IO;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SmartTaskManager.Application.Abstractions.Notifications;
using SmartTaskManager.Application.Abstractions.Persistence;
using SmartTaskManager.Application.Abstractions.Services;
using SmartTaskManager.Domain.Entities;
using SmartTaskManager.Domain.Enums;
using SmartTaskManager.Infrastructure.DependencyInjection;
using SmartTaskManager.Infrastructure.Notifications;
using SmartTaskManager.Infrastructure.Persistence;
using SmartTaskManager.Infrastructure.Repositories;
using SmartTaskManager.Infrastructure.Time;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace SmartTaskManager.Infrastructure.Tests;

[TestClass]
public sealed class InfrastructureServiceTests
{
    private static readonly DateTime DueDate = new(2026, 5, 5, 12, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void ConsoleNotificationServiceConstructor_ShouldThrowArgumentNullException_WhenWriterIsNull()
    {
        // Arrange, Act
        Action act = () => _ = new ConsoleNotificationService(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("writer");
    }

    [TestMethod]
    public void Notify_ShouldWriteInfoMessage_WhenMessageHasContent()
    {
        // Arrange
        using StringWriter writer = new();
        ConsoleNotificationService service = new(writer);

        // Act
        service.Notify("Task created.");

        // Assert
        writer.ToString().Should().Contain("[INFO] Task created.");
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void Notify_ShouldNotWriteMessage_WhenMessageIsInvalid(string? invalidMessage)
    {
        // Arrange
        using StringWriter writer = new();
        ConsoleNotificationService service = new(writer);

        // Act
        service.Notify(invalidMessage!);

        // Assert
        writer.ToString().Should().BeEmpty();
    }

    [TestMethod]
    public void NotifyTaskCompleted_ShouldWriteSuccessMessage_WhenTaskIsProvided()
    {
        // Arrange
        using StringWriter writer = new();
        ConsoleNotificationService service = new(writer);
        BaseTask task = CreateTask("Submit report");

        // Act
        service.NotifyTaskCompleted(task);

        // Assert
        writer.ToString().Should().Contain("[SUCCESS] Task 'Submit report' was marked as completed.");
    }

    [TestMethod]
    public void NotifyTaskCompleted_ShouldThrowArgumentNullException_WhenTaskIsNull()
    {
        // Arrange
        using StringWriter writer = new();
        ConsoleNotificationService service = new(writer);

        // Act
        Action act = () => service.NotifyTaskCompleted(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("task");
    }

    [TestMethod]
    public void NotifyTaskArchived_ShouldWriteInfoMessage_WhenTaskIsProvided()
    {
        // Arrange
        using StringWriter writer = new();
        ConsoleNotificationService service = new(writer);
        BaseTask task = CreateTask("Archive notes");

        // Act
        service.NotifyTaskArchived(task);

        // Assert
        writer.ToString().Should().Contain("[INFO] Task 'Archive notes' was archived.");
    }

    [TestMethod]
    public void SilentNotificationService_ShouldNotThrow_WhenNotificationsAreSent()
    {
        // Arrange
        SilentNotificationService service = new();
        BaseTask task = CreateTask("No output");

        // Act
        Action act = () =>
        {
            service.Notify("Task created.");
            service.NotifyTaskCompleted(task);
            service.NotifyTaskArchived(task);
        };

        // Assert
        act.Should().NotThrow();
    }

    [TestMethod]
    public void SystemDateTimeProvider_ShouldReturnUtcTime_WhenUtcNowIsRead()
    {
        // Arrange
        SystemDateTimeProvider provider = new();
        DateTime before = DateTime.UtcNow;

        // Act
        DateTime result = provider.UtcNow;
        DateTime after = DateTime.UtcNow;

        // Assert
        result.Kind.Should().Be(DateTimeKind.Utc);
        result.Should().BeOnOrAfter(before);
        result.Should().BeOnOrBefore(after);
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void SmartTaskManagerDbContextFactoryConstructor_ShouldThrowArgumentException_WhenConnectionStringIsInvalid(
        string? invalidConnectionString)
    {
        // Arrange, Act
        Action act = () => _ = new SmartTaskManagerDbContextFactory(invalidConnectionString!);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void SmartTaskManagerDbContextFactory_ShouldCreateDbContext_WhenConnectionStringIsValid()
    {
        // Arrange
        const string connectionString =
            "Server=(localdb)\\MSSQLLocalDB;Database=SmartTaskManagerUnitTests;Trusted_Connection=True;TrustServerCertificate=True";

        SmartTaskManagerDbContextFactory factory = new(connectionString);

        // Act
        using SmartTaskManagerDbContext dbContext = factory.CreateDbContext();

        // Assert
        dbContext.Should().NotBeNull();
    }

    [TestMethod]
    public void AddSmartTaskManagerInfrastructure_ShouldRegisterInfrastructureServices_WhenCalled()
    {
        // Arrange
        ServiceCollection services = new();

        // Act
        services.AddSmartTaskManagerInfrastructure();

        // Assert
        services.Should().Contain(descriptor =>
            descriptor.ServiceType == typeof(IDateTimeProvider)
            && descriptor.ImplementationType == typeof(SystemDateTimeProvider)
            && descriptor.Lifetime == ServiceLifetime.Singleton);

        services.Should().Contain(descriptor =>
            descriptor.ServiceType == typeof(INotificationService)
            && descriptor.ImplementationType == typeof(SilentNotificationService)
            && descriptor.Lifetime == ServiceLifetime.Singleton);

        services.Should().Contain(descriptor =>
            descriptor.ServiceType == typeof(IRepository<User>)
            && descriptor.ImplementationType == typeof(UserRepository)
            && descriptor.Lifetime == ServiceLifetime.Scoped);

        services.Should().Contain(descriptor =>
            descriptor.ServiceType == typeof(ITaskRepository)
            && descriptor.ImplementationType == typeof(TaskRepository)
            && descriptor.Lifetime == ServiceLifetime.Scoped);

        services.Should().Contain(descriptor =>
            descriptor.ServiceType == typeof(SmartTaskManagerDbContextFactory)
            && descriptor.ImplementationFactory != null
            && descriptor.Lifetime == ServiceLifetime.Singleton);
    }

    private static BaseTask CreateTask(string title)
    {
        return new PersonalTask(
            Guid.NewGuid(),
            Guid.NewGuid(),
            title,
            "Description",
            DueDate,
            TaskPriority.Medium,
            Category.CreatePersonalDefault(),
            SmartTaskManager.Domain.Enums.TaskStatus.Pending);
    }
}
