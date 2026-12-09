namespace SisoEntityMapper.Infrastructure.Storage;

public enum WorkbookOpenStatus
{
    Opened,
    NotFound,
    PasswordRequired,
    WrongPasswordOrInvalidFile,
    MadeByNewerVersion,
    DamagedContent,
}
