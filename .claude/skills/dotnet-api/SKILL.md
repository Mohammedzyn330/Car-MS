---
name: dotnet-api
description: Use when creating or changing .NET Web API controllers, services, or DTOs.
---
- Follow the existing folder layout (Controllers, Services, Models, DTOs).
- Use dependency injection. Don't create service objects with "new".
- Use async/await for database and HTTP calls.
- Return DTOs from endpoints, never entity models.
- Validate input and return proper status codes (200, 201, 400, 404).
- After changes, run dotnet build, then dotnet test.
