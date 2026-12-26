pipeline {
    // If you did not create a separate "unity-windows" node, use: agent any
    agent { label 'unity-windows' }

    options {
        timeout(time: 240, unit: 'MINUTES')
        disableConcurrentBuilds()
        buildDiscarder(logRotator(numToKeepStr: '20'))
    }

    environment {
        UNITY        = 'C:\\Program Files\\Unity\\Hub\\Editor\\6000.6.7f1\\Editor\\Unity.exe'
        // All paths below point to the Jenkins workspace (code cloned from git)
        PROJECT_DIR  = "${WORKSPACE}"
        GAME_NAME    = '3dShooter.exe'
        GAME_PATH    = "${WORKSPACE}\\Builds\\Win\\3dShooter.exe"
        TEST_PROJECT = 'AltTesterTests\\AltTesterTests.csproj'
        REPORT_DIR   = 'TestResults'
        ALT_PORT     = '13000'
    }

    stages {
        stage('Checkout') {
            steps {
                // Clones the repository configured in the job into the workspace
                checkout scm
            }
        }

        stage('Check AltTester Desktop') {
            steps {
                // AltTester Lite is started manually, so check that it is running
                powershell '''
                    $ok = Test-NetConnection -ComputerName 127.0.0.1 -Port $env:ALT_PORT -InformationLevel Quiet
                    if (-not $ok) {
                        Write-Error "AltTester Desktop is not running on port $env:ALT_PORT. Open it and start the job again."
                        exit 1
                    }
                '''
            }
        }

        stage('Build instrumented game') {
            steps {
                bat '''
                    "%UNITY%" -batchmode -quit -nographics ^
                      -projectPath "%PROJECT_DIR%" ^
                      -executeMethod CIBuild.BuildInstrumentedWindows ^
                      -outputPath "%GAME_PATH%" ^
                      -logFile "%WORKSPACE%\\unity_build.log"
                '''
            }
        }

        stage('Start game') {
            steps {
                // Without this Jenkins kills the game as soon as the step ends
                withEnv(['JENKINS_NODE_COOKIE=dontKillMe']) {
                    bat '''
                        start "Game" "%GAME_PATH%" -screen-fullscreen 0 -logFile "%WORKSPACE%\\game.log"
                    '''
                }
                powershell 'Start-Sleep -Seconds 15'
            }
        }

        stage('Run tests') {
            steps {
                // Remove results of the previous build
                bat '''
                    if exist "%REPORT_DIR%" rmdir /s /q "%REPORT_DIR%"
                    if exist results rmdir /s /q results
                '''
                // Failed tests turn the build yellow (UNSTABLE), not red
                catchError(buildResult: 'UNSTABLE', stageResult: 'FAILURE') {
                    bat 'dotnet test "%TEST_PROJECT%" --logger "junit;LogFilePath=%WORKSPACE%\\results\\junit.xml"'
                }
            }
        }
    }

    post {
        always {
            bat 'taskkill /F /IM %GAME_NAME% /T 2>nul & exit 0'

            publishHTML(target: [
                reportDir: "${env.REPORT_DIR}",
                reportFiles: 'AltTester_jenkins.html',
                reportName: 'AltTester Report',
                keepAll: true,
                alwaysLinkToLastBuild: true,
                allowMissing: true
            ])

            junit allowEmptyResults: true, testResults: 'results/*.xml'
            archiveArtifacts artifacts: '*.log', allowEmptyArchive: true
        }
    }
}