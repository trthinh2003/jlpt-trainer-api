namespace JlptTrainer.Application.Common.Interfaces
{
    public interface ICurrentUserService
    {
        Guid UserId { get; }
        bool CanManageCatalog { get; }
    }
}
