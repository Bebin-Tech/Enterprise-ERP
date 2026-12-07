using BebinEnterprise.Domain.Modules.Identity;

namespace BebinEnterprise.Domain.Tests;

public sealed class PermissionCatalogTests
{
    [Fact]
    public void CatalogContainsUniqueConcretePermissionsAndTenCompanyTemplates()
    {
        Assert.Equal(10,PermissionCatalog.CompanyRoles.Length);
        Assert.Equal(PermissionCatalog.All.Length,PermissionCatalog.All.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(PermissionCatalog.All,code=>code.Contains('*'));
        Assert.DoesNotContain("SuperAdmin",PermissionCatalog.CompanyRoles);
        Assert.Empty(PermissionCatalog.Template("SuperAdmin"));
        foreach(var role in PermissionCatalog.CompanyRoles) Assert.All(PermissionCatalog.Template(role),grant=>Assert.Contains(grant.Key,PermissionCatalog.All));
    }
    [Fact]
    public void EmployeeHasOnlySelfServiceAndDepartmentManagerCannotAcquireCompanyScope()
    {
        Assert.All(PermissionCatalog.Template("Employee"),grant=>Assert.Equal("Self",grant.Value));
        Assert.DoesNotContain("finance.journals.post",PermissionCatalog.Template("Employee").Keys);
        Assert.Equal("AssignedDepartments",PermissionCatalog.Template("DepartmentManager")["hr.employees.read"]);
        Assert.DoesNotContain("payroll.runs.post",PermissionCatalog.Template("CompanyAdmin").Keys);
    }
}
