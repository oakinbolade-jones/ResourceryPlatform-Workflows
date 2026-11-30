$assemblyPath = 'C:\Projects\ResourceryPlatform-Workflows\services\mailing\src\ResourceryPlatformWorkflow.Mailing.Application\bin\Debug\net10.0\ResourceryPlatformWorkflow.Mailing.Application.dll'
$assembly = [Reflection.Assembly]::LoadFrom($assemblyPath)
$assembly.GetManifestResourceNames() | Where-Object { $_ -like '*TEMPLATE_MAIL*' } | Sort-Object
