namespace BebinEnterprise.Domain.Modules.Identity;

public static class PermissionCatalog
{
    // Stable reference policy; never tenant business data. No wildcard grants are evaluated.
    public static readonly string[] CompanyRoles = ["CompanyAdmin", "HRManager", "FinanceManager", "Accountant", "DepartmentManager", "BranchManager", "InventoryManager", "SalesManager", "PurchaseManager", "Employee"];
    public static readonly IReadOnlyDictionary<string, string[]> Modules = new Dictionary<string, string[]>
    {
        ["organization"] = ["company.read", "company.update", "branches.read", "branches.create", "branches.update", "branches.archive", "departments.read", "departments.create", "departments.update", "departments.archive", "documents.read", "documents.upload", "documents.delete", "settings.manage"],
        ["identity"] = ["users.read", "users.invite", "users.disable", "roles.read", "roles.manage", "grants.assign", "sessions.read", "sessions.revoke"],
        ["hr"] = ["employees.read", "employees.create", "employees.update", "employees.archive", "private.read", "private.update", "documents.read", "documents.manage", "assignments.manage", "recruitment.read", "recruitment.manage", "performance.read", "performance.manage", "exits.manage"],
        ["attendance"] = ["records.read", "checkin", "checkout", "corrections.request", "corrections.approve", "shifts.read", "shifts.manage", "overtime.approve", "reports.read"],
        ["leave"] = ["types.read", "types.manage", "balances.read", "balances.adjust", "requests.read", "requests.create", "requests.cancel", "requests.approve", "requests.reject", "holidays.read", "holidays.manage"],
        ["payroll"] = ["structures.read", "structures.manage", "rules.read", "rules.manage", "runs.read", "runs.create", "runs.calculate", "runs.review", "runs.approve", "runs.post", "payslips.read", "exports.create"],
        ["inventory"] = ["products.read", "products.manage", "warehouses.read", "warehouses.manage", "stock.read", "transfers.create", "transfers.approve", "transfers.post", "adjustments.create", "adjustments.approve", "adjustments.post", "valuation.read", "reports.read"],
        ["purchasing"] = ["suppliers.read", "suppliers.manage", "requests.read", "requests.create", "requests.approve", "orders.read", "orders.create", "orders.update", "orders.approve", "orders.cancel", "receipts.read", "receipts.create", "receipts.post", "invoices.read", "invoices.create", "invoices.approve", "invoices.post", "returns.read", "returns.create", "returns.post", "reports.read"],
        ["sales"] = ["customers.read", "customers.manage", "quotations.read", "quotations.create", "quotations.update", "quotations.accept", "orders.read", "orders.create", "orders.update", "orders.confirm", "orders.cancel", "shipments.read", "shipments.create", "shipments.post", "invoices.read", "invoices.create", "invoices.post", "returns.read", "returns.create", "returns.post", "credits.create", "credits.approve", "credits.post", "reports.read"],
        ["finance"] = ["accounts.read", "accounts.manage", "journals.read", "journals.create", "journals.approve", "journals.post", "journals.reverse", "periods.read", "periods.close", "periods.reopen", "payments.read", "payments.create", "payments.approve", "payments.post", "expenses.read", "expenses.create", "expenses.approve", "expenses.post", "income.read", "income.create", "income.post", "bank.read", "bank.manage", "bank.reconcile", "taxes.read", "taxes.manage", "reports.read", "reports.export"],
        ["tasks"] = ["read", "create", "update", "assign", "complete", "comments.read", "comments.create", "comments.update", "attachments.read", "attachments.manage", "history.read"],
        ["reports"] = ["employees.read", "attendance.read", "payroll.read", "sales.read", "purchases.read", "inventory.read", "finance.read", "branches.compare", "exports.create", "exports.read"],
        ["notifications"] = ["read", "markread", "preferences.manage"],
        ["audit"] = ["events.read", "events.export", "security.read", "logins.read"],
        ["files"] = ["upload", "download"], ["dashboard"] = ["read"]
    };
    public static readonly string[] All = Modules.SelectMany(module => module.Value.Select(action => $"{module.Key}.{action}")).ToArray();

    public static IReadOnlyDictionary<string, string> Template(string role)
    {
        if (!CompanyRoles.Contains(role,StringComparer.Ordinal)) return new Dictionary<string,string>();
        var grants = new Dictionary<string, string>();
        void Add(string code, string scope = "Company") => grants[code] = scope;
        void Module(string module, string scope = "Company") { foreach (var action in Modules[module]) Add($"{module}.{action}", scope); }
        foreach (var code in new[] { "attendance.checkin", "attendance.checkout", "leave.requests.read", "leave.requests.create", "leave.requests.cancel", "leave.balances.read", "payroll.payslips.read", "notifications.read", "notifications.markread", "notifications.preferences.manage", "tasks.read", "tasks.comments.create" }) Add(code, "Self");
        if (role == "CompanyAdmin") foreach (var code in All.Where(code => !code.EndsWith(".post") && !code.EndsWith(".approve"))) Add(code);
        if (role == "HRManager") { Module("hr"); Module("attendance"); Module("leave"); foreach (var action in new[] { "read", "create", "calculate" }) Add($"payroll.runs.{action}"); }
        if (role == "FinanceManager") { Module("finance"); Module("payroll"); }
        if (role == "Accountant") foreach (var code in Modules["finance"].Where(code => code.EndsWith(".read") || code.EndsWith(".create") || code == "bank.reconcile" || code == "reports.export")) Add($"finance.{code}");
        if (role is "DepartmentManager" or "BranchManager") { var scope = role == "DepartmentManager" ? "AssignedDepartments" : "AssignedBranches"; Add("hr.employees.read", scope); Module("tasks", scope); Add("leave.requests.approve", scope); Add("attendance.reports.read", scope); }
        if (role == "InventoryManager") Module("inventory");
        if (role == "SalesManager") Module("sales");
        if (role == "PurchaseManager") Module("purchasing");
        return grants;
    }
}
