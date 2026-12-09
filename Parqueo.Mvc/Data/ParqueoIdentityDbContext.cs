using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Parqueo.Mvc.Data;

public sealed class ParqueoIdentityDbContext(
    DbContextOptions<ParqueoIdentityDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
}
