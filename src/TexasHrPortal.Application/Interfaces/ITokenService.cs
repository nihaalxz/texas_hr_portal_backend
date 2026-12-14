using TexasHrPortal.Domain.Entities;

namespace TexasHrPortal.Application.Interfaces;

public interface ITokenService
{
    (string AccessToken, string RefreshToken) GenerateTokens(HrUser user);
}
