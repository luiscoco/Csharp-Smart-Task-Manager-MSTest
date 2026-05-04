using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using SmartTaskManager.Application.Abstractions.Notifications;
using SmartTaskManager.Application.Abstractions.Persistence;
using SmartTaskManager.Application.Abstractions.Services;
using SmartTaskManager.Application.Filters;
using SmartTaskManager.Application.Services;
using SmartTaskManager.Domain.Common;
using SmartTaskManager.Domain.Entities;
using SmartTaskManager.Domain.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using DomainTaskStatus = SmartTaskManager.Domain.Enums.TaskStatus;

namespace SmartTaskManager.Application.Tests;

[TestClass]
public sealed class TaskServiceTests
{
    private static readonly DateTime CurrentUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<ITaskRepository> _taskRepository = new(MockBehavior.Strict);
    private readonly Mock<IRepository<User>> _userRepository = new(MockBehavior.Strict);
    private readonly Mock<INotificationService> _notificationService = new(MockBehavior.Strict);
    private readonly Mock<IDateTimeProvider> _dateTimeProvider = new(MockBehavior.Strict);

    public TaskServiceTests()
    {
        _dateTimeProvider
            .SetupGet(provider => provider.UtcNow)
            .Returns(CurrentUtc);
    }

    [TestMethod]
    public async Task CreatePersonalTaskAsync_ShouldCreateTask_WhenTitleIsValid()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        SetupExistingUser(userId);

        BaseTask? addedTask = null;
        SetupAddTask(task => addedTask = task);
        _notificationService.Setup(service => service.Notify("Task 'Buy milk' created successfully."));

        TaskService service = CreateService();

        // Act
        var result = await service.CreatePersonalTaskAsync(
            userId,
            "Buy milk",
            "Pick up groceries",
            CurrentUtc.AddDays(1),
            TaskPriority.Medium);

        // Assert
        result.Title.Should().Be("Buy milk");
        result.TaskType.Should().Be("Personal");
        addedTask.Should().NotBeNull();
        addedTask!.UserId.Should().Be(userId);
        addedTask.Title.Should().Be("Buy milk");
        addedTask.Status.Should().Be(DomainTaskStatus.Pending);
        _taskRepository.Verify(
            repository => repository.AddAsync(
                It.Is<BaseTask>(task => task.Title == "Buy milk" && task.UserId == userId),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task CreatePersonalTaskAsync_ShouldTrimTitle_WhenTitleHasSurroundingWhitespace()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        SetupExistingUser(userId);

        BaseTask? addedTask = null;
        SetupAddTask(task => addedTask = task);
        _notificationService.Setup(service => service.Notify("Task 'Buy milk' created successfully."));

        TaskService service = CreateService();

        // Act
        var result = await service.CreatePersonalTaskAsync(
            userId,
            "  Buy milk  ",
            "Pick up groceries",
            CurrentUtc.AddDays(1),
            TaskPriority.Medium);

        // Assert
        result.Title.Should().Be("Buy milk");
        addedTask.Should().NotBeNull();
        addedTask!.Title.Should().Be("Buy milk");
    }

    [TestMethod]
    public async Task CreatePersonalTaskAsync_ShouldSetDefaultStatusToPending_WhenTaskIsCreated()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        SetupExistingUser(userId);
        SetupAddTask();
        _notificationService.Setup(service => service.Notify("Task 'Review notes' created successfully."));

        TaskService service = CreateService();

        // Act
        var result = await service.CreatePersonalTaskAsync(
            userId,
            "Review notes",
            string.Empty,
            CurrentUtc.AddDays(1),
            TaskPriority.Low);

        // Assert
        result.Status.Should().Be(DomainTaskStatus.Pending);
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public async Task CreatePersonalTaskAsync_ShouldThrowDomainException_WhenTitleIsInvalid(string? invalidTitle)
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        SetupExistingUser(userId);
        TaskService service = CreateService();

        // Act
        Func<Task> act = () => service.CreatePersonalTaskAsync(
            userId,
            invalidTitle!,
            "Description",
            CurrentUtc.AddDays(1),
            TaskPriority.Medium);

        // Assert
        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("Task title is required.");

        _taskRepository.Verify(
            repository => repository.AddAsync(It.IsAny<BaseTask>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _notificationService.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task CreatePersonalTaskAsync_ShouldNotCallRepositories_WhenUserIdIsEmpty()
    {
        // Arrange
        TaskService service = CreateService();

        // Act
        Func<Task> act = () => service.CreatePersonalTaskAsync(
            Guid.Empty,
            "Buy milk",
            "Pick up groceries",
            CurrentUtc.AddDays(1),
            TaskPriority.Medium);

        // Assert
        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("User id is required.");

        _userRepository.VerifyNoOtherCalls();
        _taskRepository.VerifyNoOtherCalls();
        _notificationService.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task CreatePersonalTaskAsync_ShouldCallRepositoryAddAsync_WhenTaskIsValid()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        SetupExistingUser(userId);
        SetupAddTask();
        _notificationService.Setup(service => service.Notify("Task 'Plan sprint' created successfully."));

        TaskService service = CreateService();

        // Act
        await service.CreatePersonalTaskAsync(
            userId,
            "Plan sprint",
            "Prepare backlog",
            CurrentUtc.AddDays(2),
            TaskPriority.High);

        // Assert
        _taskRepository.Verify(
            repository => repository.AddAsync(It.IsAny<BaseTask>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task CreatePersonalTaskAsync_ShouldPropagateException_WhenRepositoryAddFails()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        SetupExistingUser(userId);

        InvalidOperationException repositoryException = new("Storage failed.");
        _taskRepository
            .Setup(repository => repository.AddAsync(It.IsAny<BaseTask>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(repositoryException);

        TaskService service = CreateService();

        // Act
        Func<Task> act = () => service.CreatePersonalTaskAsync(
            userId,
            "Plan sprint",
            "Prepare backlog",
            CurrentUtc.AddDays(2),
            TaskPriority.High);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Storage failed.");

        _notificationService.Verify(
            service => service.Notify(It.IsAny<string>()),
            Times.Never);
    }

    [TestMethod]
    public async Task MarkTaskAsCompletedAsync_ShouldCompleteTask_WhenTaskExists()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        Guid taskId = Guid.NewGuid();
        BaseTask task = CreateTask(taskId, userId, "Submit report");

        SetupExistingUser(userId);
        SetupExistingTask(taskId, task);
        _taskRepository
            .Setup(repository => repository.UpdateAsync(
                It.Is<BaseTask>(updatedTask => updatedTask.Id == taskId && updatedTask.Status == DomainTaskStatus.Completed),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _notificationService.Setup(service => service.NotifyTaskCompleted(task));

        TaskService service = CreateService();

        // Act
        var result = await service.MarkTaskAsCompletedAsync(userId, taskId);

        // Assert
        result.Status.Should().Be(DomainTaskStatus.Completed);
        task.Status.Should().Be(DomainTaskStatus.Completed);
        _taskRepository.Verify(
            repository => repository.UpdateAsync(task, It.IsAny<CancellationToken>()),
            Times.Once);
        _notificationService.Verify(
            service => service.NotifyTaskCompleted(task),
            Times.Once);
    }

    [TestMethod]
    public async Task MarkTaskAsCompletedAsync_ShouldPropagateException_WhenRepositoryUpdateFails()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        Guid taskId = Guid.NewGuid();
        BaseTask task = CreateTask(taskId, userId, "Submit report");

        SetupExistingUser(userId);
        SetupExistingTask(taskId, task);
        _taskRepository
            .Setup(repository => repository.UpdateAsync(It.IsAny<BaseTask>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Update failed."));

        TaskService service = CreateService();

        // Act
        Func<Task> act = () => service.MarkTaskAsCompletedAsync(userId, taskId);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Update failed.");

        _notificationService.Verify(
            service => service.NotifyTaskCompleted(It.IsAny<BaseTask>()),
            Times.Never);
    }

    [TestMethod]
    public async Task GetTaskAsync_ShouldReturnTask_WhenTaskBelongsToUser()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        Guid taskId = Guid.NewGuid();
        BaseTask task = CreateTask(taskId, userId, "Read architecture notes");

        SetupExistingUser(userId);
        SetupExistingTask(taskId, task);

        TaskService service = CreateService();

        // Act
        var result = await service.GetTaskAsync(userId, taskId);

        // Assert
        result.Id.Should().Be(taskId);
        result.Title.Should().Be("Read architecture notes");
        result.Status.Should().Be(DomainTaskStatus.Pending);
        _taskRepository.Verify(
            repository => repository.GetByIdAsync(taskId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task ListTasksAsync_ShouldReturnTasks_WhenUserExists()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        BaseTask firstTask = CreateTask(Guid.NewGuid(), userId, "Later task", CurrentUtc.AddDays(2));
        BaseTask secondTask = CreateTask(Guid.NewGuid(), userId, "Earlier task", CurrentUtc.AddDays(1));

        SetupExistingUser(userId);
        _taskRepository
            .Setup(repository => repository.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<BaseTask> { firstTask, secondTask });

        TaskService service = CreateService();

        // Act
        var result = await service.ListTasksAsync(userId);

        // Assert
        result.Should().HaveCount(2);
        result.Should().Contain(summary => summary.Id == firstTask.Id);
        result.Should().Contain(summary => summary.Id == secondTask.Id);
        result.Should().BeInAscendingOrder(summary => summary.DueDate);
    }

    [TestMethod]
    public async Task DeleteTaskAsync_ShouldRemoveTask_WhenTaskExists()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        Guid taskId = Guid.NewGuid();
        BaseTask task = CreateTask(taskId, userId, "Remove obsolete task");

        SetupExistingUser(userId);
        SetupExistingTask(taskId, task);
        _taskRepository
            .Setup(repository => repository.RemoveAsync(taskId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _notificationService.Setup(service => service.Notify("Task 'Remove obsolete task' deleted successfully."));

        TaskService service = CreateService();

        // Act
        await service.DeleteTaskAsync(userId, taskId);

        // Assert
        _taskRepository.Verify(
            repository => repository.RemoveAsync(taskId, It.IsAny<CancellationToken>()),
            Times.Once);
        _notificationService.Verify(
            service => service.Notify("Task 'Remove obsolete task' deleted successfully."),
            Times.Once);
    }

    [TestMethod]
    public async Task DeleteTaskAsync_ShouldNotRemoveTask_WhenTaskIdIsEmpty()
    {
        // Arrange
        TaskService service = CreateService();

        // Act
        Func<Task> act = () => service.DeleteTaskAsync(Guid.NewGuid(), Guid.Empty);

        // Assert
        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("Task id is required.");

        _userRepository.VerifyNoOtherCalls();
        _taskRepository.VerifyNoOtherCalls();
        _notificationService.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task GetTaskAsync_ShouldThrowDomainException_WhenTaskDoesNotExist()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        Guid taskId = Guid.NewGuid();

        SetupExistingUser(userId);
        _taskRepository
            .Setup(repository => repository.GetByIdAsync(taskId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((BaseTask?)null);

        TaskService service = CreateService();

        // Act
        Func<Task> act = () => service.GetTaskAsync(userId, taskId);

        // Assert
        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("Task not found.");
    }

    [TestMethod]
    public async Task GetTaskAsync_ShouldThrowDomainException_WhenTaskBelongsToDifferentUser()
    {
        // Arrange
        Guid userId = Guid.NewGuid();
        Guid taskId = Guid.NewGuid();
        BaseTask task = CreateTask(taskId, Guid.NewGuid(), "Someone else's task");

        SetupExistingUser(userId);
        SetupExistingTask(taskId, task);

        TaskService service = CreateService();

        // Act
        Func<Task> act = () => service.GetTaskAsync(userId, taskId);

        // Assert
        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("Task not found.");
    }

    private TaskService CreateService()
    {
        return new TaskService(
            _taskRepository.Object,
            _userRepository.Object,
            _notificationService.Object,
            _dateTimeProvider.Object,
            new HighPriorityTaskFilter(),
            new StatusTaskFilter(),
            new OverdueTaskFilter());
    }

    private User SetupExistingUser(Guid userId)
    {
        User user = new(userId, "Alice");

        _userRepository
            .Setup(repository => repository.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        return user;
    }

    private void SetupExistingTask(Guid taskId, BaseTask task)
    {
        _taskRepository
            .Setup(repository => repository.GetByIdAsync(taskId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(task);
    }

    private void SetupAddTask(Action<BaseTask>? callback = null)
    {
        _taskRepository
            .Setup(repository => repository.AddAsync(It.IsAny<BaseTask>(), It.IsAny<CancellationToken>()))
            .Callback<BaseTask, CancellationToken>((task, _) => callback?.Invoke(task))
            .Returns(Task.CompletedTask);
    }

    private static BaseTask CreateTask(
        Guid taskId,
        Guid userId,
        string title,
        DateTime? dueDate = null,
        TaskPriority priority = TaskPriority.Medium,
        DomainTaskStatus status = DomainTaskStatus.Pending)
    {
        return new PersonalTask(
            taskId,
            userId,
            title,
            "Description",
            dueDate ?? CurrentUtc.AddDays(1),
            priority,
            Category.CreatePersonalDefault(),
            status);
    }
}
