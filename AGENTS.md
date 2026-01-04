# Project AI Agent Instructions (AGENTS.md)

This file provides persistent guidance to AI coding agents about this repository. It sets expectations on project context, coding style, build/test workflows, and behavior constraints. AI agents should consult this before generating or modifying code.

---

## 1. Core Project Overview

@./ai-instructions/project-overview.md

---

## 2. Coding Style & Conventions

These guidelines apply to all generated C#/.NET code.

@./ai-instructions/coding-style.md

---

## 3. Architecture & Domain Principles

Describe project layers, domain rules, and design patterns.

@./ai-instructions/architecture.md

---

## 4. Build & Test Workflows

How to build, test, and validate changes programmatically.

@./ai-instructions/build-and-test.md

---

## 5. Constraints & Boundaries

- Do not modify CI/CD manifests unless explicitly requested.
- Do not introduce secrets (keys, credentials) into the repo.
- Avoid changes to `third_party/` or vendor folders unless scoped to a specific fix.
- Ask before adding any new major dependency.

---

## Sample Referenced Files

Below are starter examples for the referenced files — you can place these under `ai-instructions/` and expand them over time.

- `ai-instructions/project-overview.md`
- `ai-instructions/coding-style.md`
- `ai-instructions/architecture.md`
- `ai-instructions/build-and-test.md`
