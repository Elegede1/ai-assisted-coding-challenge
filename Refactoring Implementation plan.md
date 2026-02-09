Refactoring Exchange Rate System Implementation Plan
Goal Description
Refactor the legacy 
ExchangeRateRepository
 into a modular architecture to improve maintainability, extensibility, and robustness. The new design separates concerns into Orchestration (Service), Caching (Cache), Persistence (Repository), Domain Logic (Calculator), and Data Retrieval (Provider). Logic will be centralized in ExchangeRateService to handle 
GetRate
 flow with concurrency control and circuit/breaker resilience.

User Review Required
IMPORTANT

Interface Changes: The main entry point IExchangeRateRepository.GetRate will be replaced by IExchangeRateService.GetRate. The API 
Program.cs
 will be updated to use the new service. Breaking Change: IExchangeRateService.GetRate will make source and frequency optional, defaulting to automatic resolution.

NOTE

Data Store: The existing 
IExchangeRateDataStore
 and 
InMemoryExchangeRateDataStore
 will be preserved and used by the refactored 
RateRepository
.

Proposed Changes
Core Interfaces
[NEW] 
IExchangeRateService.cs
Defines 
GetRate
 and UpsertRate.
GetRate
 signature simplifies to optional source/frequency.
[NEW] 
IRateCache.cs
Defines in-memory caching contract (
Get
, 
Set
, Remove).
Implementation will use IMemoryCache for thread safety.
[NEW] 
IRateCalculator.cs
Encapsulates Pegged Currency logic and Cross-Currency calculations.
[MODIFY] 
IExchangeRateRepository.cs
Simplify to focus purely on persistence (CRUD), removing business logic.
Contract focuses on 
Get
 (from DB) and 
Save
 (to DB).
Core Implementation
[NEW] 
ExchangeRateService.cs
Orchestration:
Check Cache.
Check Repository (DB).
If missing -> Fetch from Provider (with Circuit Breaker & Fallback).
Save to DB first (Consistency).
Update Cache (if DB success).
Concurrency: Use SemaphoreSlim (keyed by currency/date) to prevent cache stampede on missing rates.
Resilience: If provider fails, return stale data from Repository (if available) or throw explicit error.
[NEW] 
RateCache.cs
Implements IRateCache using IMemoryCache.
Policy: Sliding expiration (24h) or end-of-month.
Negative Caching: Cache "Not Found" for 1h to prevent hammering.
[NEW] 
RateCalculator.cs
Handles recursive Pegged Currency lookups.
Handles Cross-Currency triangulation.
[MODIFY] 
ExchangeRateRepository.cs
Refactor: Remove all caching, provider calls, and calculation logic.
Focus: Interact only with 
IExchangeRateDataStore
.
API Layer
[MODIFY] 
Program.cs
Register IExchangeRateService (Scoped).
Register IRateCache (Singleton).
Register IRateCalculator (Singleton/Transient).
Register 
IExchangeRateRepository
 (Singleton/Scoped - bridging to Singleton Store for now).
Update API Endpoint to inject IExchangeRateService.
Verification Plan
Automated Tests
Run dotnet test to verify all existing Integration Tests pass.
The Integration Tests in 
ExchangeRateIntegrationTests.cs
 test the API endpoint GET /api/rates. Since we are updating the API to use the new Service, these tests will verify the entire refactored stack end-to-end.
Verification Steps
Refactor: Apply changes.
Build: Run dotnet build.
Test: Run dotnet test. All 13+ tests must pass.





