# catalog-storage Specification

## Purpose

Operators can choose persistent storage for QR designs and run the same API image with either supported database.

## Requirements

### Requirement: Select one persistent database
The API SHALL use the configured database for all management and render requests. It SHALL accept `Storage:Provider` values `Sqlite` and `PostgreSql`, use `ConnectionStrings:QrRender` for the connection and support double-underscore environment overrides.

#### Scenario: Local defaults
- **WHEN** the API starts with no storage settings
- **THEN** it uses a persistent local SQLite file and can serve the shipped templates

#### Scenario: Select PostgreSQL
- **WHEN** the operator sets `Storage__Provider=PostgreSql` and supplies a valid `ConnectionStrings__QrRender`
- **THEN** the API reads and writes the selected PostgreSQL database without requiring a SQLite file

#### Scenario: Invalid or unavailable storage
- **WHEN** the provider is unknown, the PostgreSQL connection is missing, or database initialization fails
- **THEN** startup fails with a diagnostic that omits credentials and the API serves no fallback catalog

### Requirement: Initialize the catalog once
The system SHALL prepare the schema and import the shipped catalog before first use on either provider. Subsequent upgrades SHALL preserve user changes.

#### Scenario: New database
- **WHEN** initialization completes on an empty database
- **THEN** templates 1 through 29, 25 frames, 28 balls, 21 complete body styles and seven logos are available with their original keys and content

#### Scenario: Interrupted import
- **WHEN** first import fails partway and the operator restarts after correcting the cause
- **THEN** no partially imported catalog is served and the next successful import contains each entry once

#### Scenario: Existing catalog
- **WHEN** the operator restarts after editing or deleting defaults, even after deleting every entry
- **THEN** the catalog retains the committed state without restoring any deleted entries

### Requirement: Persist data across container replacement
The same non-root API image SHALL support both providers without rebuilding.

#### Scenario: SQLite volume
- **WHEN** a container using a writable volume at `/data` and a database file there is replaced with one using the same volume
- **THEN** the replacement can read and modify the previously saved catalog

#### Scenario: PostgreSQL service
- **WHEN** the operator replaces the API container while retaining the PostgreSQL 18 service and its database
- **THEN** the replacement can render a previously saved template and persist further edits
