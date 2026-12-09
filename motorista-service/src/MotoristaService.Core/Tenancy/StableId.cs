using System.Security.Cryptography;
using System.Text;

namespace MotoristaService.Core.Tenancy;

//Guild determisitico a partir do _id do Bubble: o mesmo 
// usuário gera sempre o mesmo Guid
public static class StableId
{
    private const int GuidLength = 16;

    public static Guid FromBubbleId(string bubbleId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(bubbleId));
        return new Guid(hash.AsSpan(0, GuidLength));
    }
}