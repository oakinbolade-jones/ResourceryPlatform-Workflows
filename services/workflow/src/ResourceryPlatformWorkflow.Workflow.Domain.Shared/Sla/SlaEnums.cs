namespace ResourceryPlatformWorkflow.Workflow.Sla;

// Persisted storage values; never renumber. They do not imply approved business rules.
public enum SlaVersionStatus : short { Draft = 0, Published = 1 }
public enum SlaRuleScope : short { Service = 0, Task = 1 }
public enum SlaDirection : short { Before = 0, After = 1 }
public enum SlaDurationUnit : short { WorkingHours = 0, WorkingDays = 1, CalendarHours = 2, CalendarDays = 3 }