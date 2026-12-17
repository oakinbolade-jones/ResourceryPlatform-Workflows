namespace ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;

// Persisted values: do not renumber after a migration has been deployed.
public enum DefinitionStatus : short { Draft = 0, Published = 1 }
public enum DefinitionStepType : short { Start = 0, Task = 1, Review = 2, Approval = 3, Rejection = 4, Decision = 5, Notification = 6, Parallel = 7, End = 8 }
public enum DefinitionParallelMode : short { Split = 0, Join = 1 }
public enum DefinitionDurationUnit : short { WorkingHours = 0, WorkingDays = 1, CalendarHours = 2, CalendarDays = 3 }
public enum StepAssignmentMode : short { AnyEligible = 0, SpecificAssigned = 1, Supervisor = 2, Manual = 3, FirstAvailable = 4 }
// Additional organization policies require an explicit design and migration.
public enum StepOrganizationScopeMode : short { ExactOrganizationUnit = 0 }
public enum ConditionNodeType : short { And = 0, Or = 1, Not = 2, Predicate = 3 }
public enum ConditionOperator : short { Equal = 0, NotEqual = 1, LessThan = 2, LessThanOrEqual = 3, GreaterThan = 4, GreaterThanOrEqual = 5, IsNull = 6, IsNotNull = 7 }
public enum ConditionValueType : short { Boolean = 0, Decimal = 1, Text = 2, Date = 3, DateTime = 4, Choice = 5 }