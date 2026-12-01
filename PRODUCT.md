# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Stack

React and Vite, as requested for the public home page.

## Users

- **Confirmed:** Guests can view the home page without signing in.
- **Inferred from the project README:** Passengers use the system to find train journeys, book tickets, and follow journey progress.
- **Documented roles:** Admins manage railway data; station officers report train events.

## Product Purpose

The project is a train ticket booking and estimated tracking system for journeys between Egyptian railway stations. Its stated goal is to make booking and journey progress easier to follow.

## Positioning

Undecided. The repository does not establish a differentiated market claim.

## Operating Context

Passengers use the web experience to look up journeys between stations. The home page must be accessible to guests without an account.

## Capabilities and Constraints

- The ASP.NET Core API currently exposes public read-only station endpoints and authentication endpoints.
- The repository includes recurring train schedule templates and fare import data. The schedule templates are not date-specific journeys.
- Journey search and booking endpoints are not currently present in the API.
- Deployment target and production API origin are undecided.

## Evidence on Hand

- Product scope and user roles: `README.md`.
- Train schedule and fare source metadata: `TrainSystem.Api/Data/Import/`.
- No confirmed customer testimonials, market metrics, or production service availability claims are present.

## Product Principles

- Let guests inspect public journey information without requiring an account.
- Distinguish recurring schedule templates from date-specific journey results.
- Keep passenger tasks understandable in Arabic.
