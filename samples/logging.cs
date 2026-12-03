#!/usr/bin/env dotnet
#:include ../fibakit-logging.cs

// dotnet run samples/logging.cs

LogInfo("Starting deployment");
LogWarn("Configuration file not found; using defaults");
LogError("Deployment failed");
