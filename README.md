# ClearNugetPackageCache

This tool cleans-up NuGet global package cache from old/outdated package versions.
By default it deletes the version folders older than 180 days but keeps the latest version even if its folder is older than 180 days.
You can override it using the following command line options:
* --keepOneLatestOnly to delete all older versions except the latest version (version age doesn't matter). 
* --maxDays:XXX to remove packages versions older than XXX days (180 days by default), except the latest version. E.g. --maxDays:365
* --maxMonths:XXX to remove packages versions older than XXX months, except the latest version. E.g. --maxMonths:12.
* --dontKeepLatestVersion - to delete the latest package versions too if they older then maxDays/maxMonths

The tool cleans-up global-packages folder taken from the NUGET_PACKAGES environment variable or located in %userprofile%\.nuget\packages, if NUGET_PACKAGES is not set,
and also http-cache folder taken from the NUGET_HTTP_CACHE_PATH environment variable or located in %LOCALAPPDATA%\NuGet\v3-cache, if NUGET_HTTP_CACHE_PATH is not set. 

## Tests

Run the test suite with:

```
dotnet test ClearNugetPackageCache.sln
```

Yury Malich, 2024