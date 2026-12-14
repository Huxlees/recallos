using Microsoft.AspNetCore.Identity;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public sealed class NonDemoStaffValidator : IUserValidator<Staff>, IPasswordValidator<Staff>
{
    public Task<IdentityResult> ValidateAsync(UserManager<Staff> manager, Staff user) =>
        Task.FromResult(DemoData.IsFixtureEmail(user.Email)
            ? IdentityResult.Failed(new IdentityError
            {
                Code = "ReservedDemoEmail",
                Description = "Use a staff email outside the synthetic demo address space."
            })
            : IdentityResult.Success);

    public Task<IdentityResult> ValidateAsync(UserManager<Staff> manager, Staff user, string? password) =>
        Task.FromResult(password == DemoData.DefaultPassword
            ? IdentityResult.Failed(new IdentityError
            {
                Code = "ReservedDemoPassword",
                Description = "Choose a password other than the published synthetic fixture password."
            })
            : IdentityResult.Success);
}
